using AetherVault.Data;
using AetherVault.Models;

namespace AetherVault.Services;

/// <summary>
/// Coordinates price database startup, lookups, collection value, and warm caches.
/// </summary>
public sealed class PriceService : IPriceService, IDisposable
{
    private readonly ICollectionRepository _collectionRepository;
    private readonly CollectionVersionTracker _collectionVersion;
    private readonly CatalogUpdateGate _gate;
    private readonly SemaphoreSlim _priceInitLock = new(1, 1);
    private CardPriceManager? _priceManager;
    private bool _disposed;

    private double _cachedTotalValue;
    private DateTime _totalValueCacheExpiry = DateTime.MinValue;
    private string _cachedTotalValueVendorKey = "";
    private static readonly TimeSpan TotalValueCacheTtl = TimeSpan.FromMinutes(15);

    private readonly object _warmCollectionPricesLock = new();
    private Dictionary<string, CardPriceData>? _warmCollectionPrices;
    private int _warmCollectionPricesVersion = -1;
    private string _warmCollectionPricesVendorKey = "";

    public PriceService(
        ICollectionRepository collectionRepository,
        CollectionVersionTracker collectionVersion,
        CatalogUpdateGate gate)
    {
        _collectionRepository = collectionRepository;
        _collectionVersion = collectionVersion;
        _gate = gate;
    }

    public event Action<string, int>? OnPriceSyncProgress;
    public event Action<string>? OnDatabaseUpdateAvailable;
    public event Action? OnPricesUpdated;
    public Action? OnPricesReady { get; set; }

    public void AllowPriceStartup()
    {
        if (!_gate.TryAllowPriceStartup())
            Logger.LogStuff("Price startup deferred: card database update in progress.", LogLevel.Info);
    }

    public void StartPricesInBackground()
    {
        if (!CanRunPriceWork())
            return;

        _ = Task.Run(async () =>
        {
            try
            {
                await InitializePricesAsync().ConfigureAwait(false);
                if (PricePreferences.CollectionPriceDisplayEnabled)
                    await WarmCollectionPriceCachesAsync().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                Logger.LogStuff($"Background price start failed: {ex.Message}", LogLevel.Warning);
            }
        });
    }

    public async Task InitializePricesAsync()
    {
        if (!CanRunPriceWork())
            return;

        await _priceInitLock.WaitAsync();
        try
        {
            if (!CanRunPriceWork())
                return;

            if (_priceManager != null) return;

            _priceManager = new CardPriceManager();
            _priceManager.SetCanRunPriceSync(CanRunPriceWork);
            await _priceManager.InitializeAsync();

            if (!CanRunPriceWork())
            {
                _priceManager.Dispose();
                _priceManager = null;
                return;
            }

            _priceManager.OnProgress = (msg, pct) => OnPriceSyncProgress?.Invoke(msg, pct);
            _priceManager.OnDatabaseUpdateAvailable = version => OnDatabaseUpdateAvailable?.Invoke(version);
            _priceManager.OnLoadComplete = (success, message) =>
            {
                if (success)
                {
                    var ready = OnPricesReady;
                    OnPricesReady = null;
                    ready?.Invoke();
                    OnPricesUpdated?.Invoke();
                }
            };

            _priceManager.CheckForUpdates();
            _priceManager.StartPeriodicCheck();

            if (await _priceManager.HasPriceDataAsync())
                OnPricesUpdated?.Invoke();
        }
        finally
        {
            _priceInitLock.Release();
        }
    }

    public async Task DisablePricesSubsystemAsync()
    {
        if (PricePreferences.PricesDataEnabled)
            return;

        await StopPricesSubsystemAsync();
    }

    public async Task StopPricesSubsystemAsync()
    {
        await _priceInitLock.WaitAsync();
        try
        {
            var manager = _priceManager;
            _priceManager = null;
            if (manager != null)
            {
                await manager.CancelAndWaitAsync().ConfigureAwait(false);
                manager.Dispose();
            }
            ClearWarmCollectionPrices();
        }
        finally
        {
            _priceInitLock.Release();
        }
    }

    public void NotifyAppResumedForPrices()
    {
        if (!CanRunPriceWork())
            return;

        StartPricesInBackground();
    }

    public async Task MarkDatabaseUpdatedAsync()
    {
        if (_priceManager != null)
            await _priceManager.MarkDatabaseUpdatedAsync();
    }

    public async Task<(bool found, CardPriceData prices)> GetCardPricesAsync(string uuid)
    {
        return _priceManager != null
            ? await _priceManager.GetCardPricesAsync(uuid)
            : (false, CardPriceData.Empty);
    }

    public async Task<Dictionary<string, CardPriceData>> GetCardPricesBulkAsync(IEnumerable<string> uuids)
    {
        return _priceManager != null
            ? await _priceManager.GetCardPricesBulkAsync(uuids)
            : [];
    }

    public async Task<Dictionary<string, CardPriceData>> GetCollectionCardPricesAsync()
    {
        return _priceManager != null
            ? await _priceManager.GetCardPricesForCollectionAsync()
            : [];
    }

    public async Task<double> GetCollectionTotalValueAsync()
    {
        if (!PricePreferences.PricesDataEnabled || !PricePreferences.CollectionPriceDisplayEnabled)
            return 0;

        if (_priceManager == null) return 0;

        var vendorPriority = PriceDisplayHelper.GetVendorPriority();
        var vendorKey = string.Join(",", vendorPriority.Select(v => v.ToString()));

        if (DateTime.UtcNow < _totalValueCacheExpiry &&
            string.Equals(vendorKey, _cachedTotalValueVendorKey, StringComparison.Ordinal))
            return _cachedTotalValue;

        var total = await _priceManager.GetCollectionTotalValueAsync(vendorPriority);

        _cachedTotalValue = total;
        _totalValueCacheExpiry = DateTime.UtcNow.Add(TotalValueCacheTtl);
        _cachedTotalValueVendorKey = vendorKey;
        return total;
    }

    public async Task WarmCollectionPriceCachesAsync()
    {
        if (!PricePreferences.PricesDataEnabled || !PricePreferences.CollectionPriceDisplayEnabled || _priceManager == null)
            return;

        var stats = await _collectionRepository.GetCollectionStatsAsync().ConfigureAwait(false);
        if (stats.TotalCards == 0)
        {
            CommitWarmCollectionPrices(new Dictionary<string, CardPriceData>(StringComparer.Ordinal), _collectionVersion.Version, VendorKeyForWarmCache());
            await GetCollectionTotalValueAsync().ConfigureAwait(false);
            return;
        }

        var versionStart = _collectionVersion.Version;
        var vendorKeyStart = VendorKeyForWarmCache();

        var totalTask = GetCollectionTotalValueAsync();
        var mapTask = GetCollectionCardPricesAsync();
        await Task.WhenAll(totalTask, mapTask).ConfigureAwait(false);

        if (_collectionVersion.Version != versionStart || !string.Equals(VendorKeyForWarmCache(), vendorKeyStart, StringComparison.Ordinal))
            return;

        CommitWarmCollectionPrices(mapTask.Result, versionStart, vendorKeyStart);
    }

    public bool TryCopyWarmCollectionPricesIfCurrent(int version, string vendorKey, Dictionary<string, CardPriceData> target)
    {
        lock (_warmCollectionPricesLock)
        {
            if (_warmCollectionPrices is null
                || _warmCollectionPricesVersion != version
                || !string.Equals(_warmCollectionPricesVendorKey, vendorKey, StringComparison.Ordinal))
                return false;

            target.Clear();
            foreach (var kv in _warmCollectionPrices)
                target[kv.Key] = kv.Value;
            return true;
        }
    }

    public void InvalidateCollectionPriceCaches()
    {
        _totalValueCacheExpiry = DateTime.MinValue;
        _cachedTotalValueVendorKey = "";
        ClearWarmCollectionPrices();
    }

    public async Task TrySeedReferenceBaselineForRowAsync(string cardUuid)
    {
        if (!PricePreferences.PricesDataEnabled || _priceManager == null)
            return;
        if (string.IsNullOrEmpty(cardUuid))
            return;

        var flags = await _collectionRepository.TryGetFinishFlagsAsync(cardUuid).ConfigureAwait(false);
        if (flags is not var (isFoil, isEtched))
            return;

        var (found, priceData) = await GetCardPricesAsync(cardUuid).ConfigureAwait(false);
        if (!found)
            return;

        var unit = PriceDisplayHelper.GetNumericPrice(priceData, isFoil, isEtched);
        if (unit <= 0)
            return;

        await _collectionRepository.TrySetReferenceBaselineIfMissingAsync(cardUuid, unit, DateTime.UtcNow).ConfigureAwait(false);
    }

    public bool HasActivePriceManager => _priceManager != null;

    private bool CanRunPriceWork() =>
        PricePreferences.PricesDataEnabled && _gate.CanStartPrices;

    private static string VendorKeyForWarmCache()
    {
        var p = PriceDisplayHelper.GetVendorPriority();
        return p.Length == 0 ? "" : string.Join(',', p.Select(static v => v.ToString()));
    }

    private void CommitWarmCollectionPrices(
        Dictionary<string, CardPriceData> map,
        int version,
        string vendorKey)
    {
        lock (_warmCollectionPricesLock)
        {
            _warmCollectionPrices = new Dictionary<string, CardPriceData>(map, StringComparer.Ordinal);
            _warmCollectionPricesVersion = version;
            _warmCollectionPricesVendorKey = vendorKey;
        }
    }

    private void ClearWarmCollectionPrices()
    {
        lock (_warmCollectionPricesLock)
        {
            _warmCollectionPrices = null;
            _warmCollectionPricesVersion = -1;
            _warmCollectionPricesVendorKey = "";
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _priceManager?.Cancel();
        _priceManager?.Dispose();
        _priceInitLock.Dispose();
    }
}
