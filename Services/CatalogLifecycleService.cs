using AetherVault.Data;

namespace AetherVault.Services;

/// <summary>
/// Connects, downloads, and replaces the MTG catalog database, and coordinates startup locking.
/// </summary>
public sealed class CatalogLifecycleService : ICatalogLifecycleService, IDisposable
{
    private readonly DatabaseManager _databaseManager;
    private readonly ICardRepository _cardRepository;
    private readonly ImageDownloadService _imageService;
    private readonly IPriceService _priceService;
    private readonly CatalogUpdateGate _gate;
    private readonly SemaphoreSlim _startupLock = new(1, 1);
    private CancellationTokenSource? _downloadCts;
    private bool? _ftsAvailable;
    private bool _disposed;

    public CatalogLifecycleService(
        DatabaseManager databaseManager,
        ICardRepository cardRepository,
        ImageDownloadService imageDownloadService,
        IPriceService priceService,
        CatalogUpdateGate gate)
    {
        _databaseManager = databaseManager;
        _cardRepository = cardRepository;
        _imageService = imageDownloadService;
        _priceService = priceService;
        _gate = gate;
    }

    public DatabaseManager DatabaseManager => _databaseManager;

    public bool IsMtgDatabaseUpdating => _gate.MtgDatabaseUpdating;

    public event Action<string, int>? OnProgress;
    public event Action? OnDatabaseReady;
    public event Action<bool>? OnDatabaseError;
    public event Action? OnDownloadCancelled;
    public event Action? MtgDatabaseReplacing;
    public event Action? MtgDatabaseReplaced;

    public async Task<bool> InitializeAsync()
    {
        var mtgPath = AppDataManager.GetMtgDatabasePath();
        var collectionPath = AppDataManager.GetCollectionDatabasePath();
        var connected = await _databaseManager.ConnectAsync(mtgPath, collectionPath, AppDataManager.GetAppDataPath());
        if (connected)
        {
            _gate.MarkMtgDatabaseReady();
            NotifyMtgDatabaseReplaced();
        }
        return connected;
    }

    public async Task PrepareForMtgDatabaseReplacementAsync()
    {
        Logger.LogStuff("Preparing for MTG database replacement.", LogLevel.Info);
        _gate.BeginMtgDatabaseUpdate();
        _imageService.CancelPendingDownloads();
        _ftsAvailable = null;
        await _priceService.StopPricesSubsystemAsync().ConfigureAwait(false);

        if (MainThread.IsMainThread)
            MtgDatabaseReplacing?.Invoke();
        else
            await MainThread.InvokeOnMainThreadAsync(() => MtgDatabaseReplacing?.Invoke()).ConfigureAwait(false);
    }

    public void NotifyMtgDatabaseReplaced()
    {
        _ftsAvailable = null;
        if (MainThread.IsMainThread)
            MtgDatabaseReplaced?.Invoke();
        else
            MainThread.BeginInvokeOnMainThread(() => MtgDatabaseReplaced?.Invoke());
    }

    public async Task<bool> EnsureInitializedAsync()
    {
        if (_databaseManager.IsConnected) return true;
        return await InitializeAsync();
    }

    public async Task<bool> IsFtsAvailableAsync()
    {
        if (_ftsAvailable.HasValue) return _ftsAvailable.Value;
        if (!_databaseManager.IsConnected) return false;
        _ftsAvailable = await _cardRepository.HasFtsAsync();
        return _ftsAvailable.Value;
    }

    public void Disconnect()
    {
        if (_databaseManager.IsConnected)
            _databaseManager.Disconnect();
        _ftsAvailable = null;
    }

    public async Task DisconnectAsync()
    {
        if (_databaseManager.IsConnected)
            await _databaseManager.DisconnectAsync();
        _ftsAvailable = null;
    }

    public bool TryBeginStartup() => _startupLock.Wait(0);

    public void EndStartup() => _startupLock.Release();

    public async Task WaitForStartupReleasedAsync(CancellationToken cancellationToken = default)
    {
        await _startupLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        _startupLock.Release();
    }

    public Task<(bool updateAvailable, string localVersion, string remoteVersion)> CheckForMainDatabaseUpdateAsync() =>
        AppDataManager.CheckForDatabaseUpdateAsync();

    public void DownloadDatabase()
    {
        _downloadCts?.Cancel();
        _downloadCts = new CancellationTokenSource();
        var ct = _downloadCts.Token;

        AppDataManager.OnProgress = (msg, pct) => OnProgress?.Invoke(msg, pct);

        _ = Task.Run(async () =>
        {
            bool success;
            try
            {
                await PrepareForMtgDatabaseReplacementAsync().ConfigureAwait(false);
                await DisconnectAsync().ConfigureAwait(false);
                success = await AppDataManager.DownloadDatabaseAsync(ct);
            }
            catch (OperationCanceledException)
            {
                await ReconnectExistingDatabaseAsync().ConfigureAwait(false);
                OnDownloadCancelled?.Invoke();
                return;
            }

            if (ct.IsCancellationRequested)
            {
                await ReconnectExistingDatabaseAsync().ConfigureAwait(false);
                OnDownloadCancelled?.Invoke();
                return;
            }

            if (success)
            {
                try
                {
                    if (!await InitializeAsync())
                    {
                        _gate.MarkMtgDatabaseReady();
                        OnDatabaseError?.Invoke(false);
                        return;
                    }

                    OnDatabaseReady?.Invoke();
                    ResumePricesAfterDatabaseUpdate();
                }
                catch (Exception ex)
                {
                    Logger.LogStuff($"Post-download init failed: {ex.Message}", LogLevel.Error);
                    _gate.MarkMtgDatabaseReady();
                    OnDatabaseError?.Invoke(false);
                }
            }
            else
            {
                await ReconnectExistingDatabaseAsync().ConfigureAwait(false);
                OnDatabaseError?.Invoke(false);
            }
        });
    }

    public void CancelDownload() => _downloadCts?.Cancel();

    private async Task ReconnectExistingDatabaseAsync()
    {
        try
        {
            if (!_databaseManager.IsConnected && AppDataManager.MtgDatabaseExists())
                await InitializeAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Logger.LogStuff($"Reconnect after cancelled/failed DB update: {ex.Message}", LogLevel.Warning);
        }
        finally
        {
            _gate.MarkMtgDatabaseReady();
        }

        ResumePricesAfterDatabaseUpdate();
    }

    private void ResumePricesAfterDatabaseUpdate()
    {
        if (!PricePreferences.PricesDataEnabled || !_databaseManager.IsConnected)
            return;

        try
        {
            _priceService.AllowPriceStartup();
            _priceService.StartPricesInBackground();
        }
        catch (Exception ex)
        {
            Logger.LogStuff($"Resume prices after DB update: {ex.Message}", LogLevel.Warning);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _downloadCts?.Cancel();
        _downloadCts?.Dispose();
        _startupLock.Dispose();
    }
}
