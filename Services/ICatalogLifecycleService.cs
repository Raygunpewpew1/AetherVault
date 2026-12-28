using AetherVault.Data;

namespace AetherVault.Services;

/// <summary>
/// Owns MTG/collection database connect, startup locking, download/replace, and related UI events.
/// </summary>
public interface ICatalogLifecycleService
{
    DatabaseManager DatabaseManager { get; }

    bool IsMtgDatabaseUpdating { get; }

    event Action<string, int>? OnProgress;
    event Action? OnDatabaseReady;
    event Action<bool>? OnDatabaseError;
    event Action? OnDownloadCancelled;
    event Action? MtgDatabaseReplacing;
    event Action? MtgDatabaseReplaced;

    Task<bool> InitializeAsync();
    Task<bool> EnsureInitializedAsync();
    Task<bool> IsFtsAvailableAsync();
    void Disconnect();
    Task DisconnectAsync();

    bool TryBeginStartup();
    void EndStartup();
    Task WaitForStartupReleasedAsync(CancellationToken cancellationToken = default);

    Task<(bool updateAvailable, string localVersion, string remoteVersion)> CheckForMainDatabaseUpdateAsync();
    void DownloadDatabase();
    void CancelDownload();

    Task PrepareForMtgDatabaseReplacementAsync();
    void NotifyMtgDatabaseReplaced();
}
