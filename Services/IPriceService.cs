namespace AetherVault.Services;

/// <summary>
/// Price database lifecycle, lookups, collection value, and warm caches.
/// </summary>
public interface IPriceService
{
    event Action<string, int>? OnPriceSyncProgress;
    event Action<string>? OnDatabaseUpdateAvailable;
    event Action? OnPricesUpdated;

    Action? OnPricesReady { get; set; }

    void AllowPriceStartup();
    Task InitializePricesAsync();
    void StartPricesInBackground();
    Task DisablePricesSubsystemAsync();
    Task StopPricesSubsystemAsync();
    void NotifyAppResumedForPrices();
    Task MarkDatabaseUpdatedAsync();

    Task<(bool found, CardPriceData prices)> GetCardPricesAsync(string uuid);
    Task<Dictionary<string, CardPriceData>> GetCardPricesBulkAsync(IEnumerable<string> uuids);
    Task<Dictionary<string, CardPriceData>> GetCollectionCardPricesAsync();
    Task<double> GetCollectionTotalValueAsync();
    Task WarmCollectionPriceCachesAsync();
    bool TryCopyWarmCollectionPricesIfCurrent(int version, string vendorKey, Dictionary<string, CardPriceData> target);

    bool HasActivePriceManager { get; }

    void InvalidateCollectionPriceCaches();
    Task TrySeedReferenceBaselineForRowAsync(string cardUuid);
}
