using AetherVault.Data;
using AetherVault.Models;

namespace AetherVault.Services;

/// <summary>
/// Collection mutations and queries. Price-cache invalidation and baseline seeding stay on <see cref="IPriceService"/>.
/// </summary>
public sealed class CollectionService : ICollectionService
{
    private readonly ICollectionRepository _collectionRepository;
    private readonly IPriceService _priceService;
    private readonly CollectionVersionTracker _versionTracker;

    public CollectionService(
        ICollectionRepository collectionRepository,
        IPriceService priceService,
        CollectionVersionTracker versionTracker)
    {
        _collectionRepository = collectionRepository;
        _priceService = priceService;
        _versionTracker = versionTracker;
        _versionTracker.Changed += () => CollectionChanged?.Invoke();
    }

    public int CollectionVersion => _versionTracker.Version;

    public event Action? CollectionChanged;

    public async Task AddCardToCollectionAsync(string cardUuid, int quantity = 1, bool isFoil = false, bool isEtched = false)
    {
        await _collectionRepository.AddCardAsync(cardUuid, quantity, isFoil, isEtched);
        InvalidateAfterMutation();
        await _priceService.TrySeedReferenceBaselineForRowAsync(cardUuid).ConfigureAwait(false);
    }

    public async Task AddCardsToCollectionBulkAsync(IEnumerable<(string cardUUID, int quantity, bool isFoil, bool isEtched)> cards)
    {
        await _collectionRepository.AddCardsBulkAsync(cards);
        InvalidateAfterMutation();
        foreach (var uuid in cards.Select(static c => c.cardUUID).Where(static u => !string.IsNullOrEmpty(u)).Distinct(StringComparer.Ordinal))
            await _priceService.TrySeedReferenceBaselineForRowAsync(uuid).ConfigureAwait(false);
    }

    public async Task RemoveCardFromCollectionAsync(string cardUuid)
    {
        await _collectionRepository.RemoveCardAsync(cardUuid);
        InvalidateAfterMutation();
    }

    public async Task UpdateCardQuantityAsync(string cardUuid, int quantity, bool isFoil = false, bool isEtched = false)
    {
        await _collectionRepository.UpdateQuantityAsync(cardUuid, quantity, isFoil, isEtched);
        InvalidateAfterMutation();
        if (quantity > 0)
            await _priceService.TrySeedReferenceBaselineForRowAsync(cardUuid).ConfigureAwait(false);
    }

    public async Task<int> RecaptureAllCollectionPriceBaselinesAsync(CancellationToken cancellationToken = default)
    {
        if (!PricePreferences.PricesDataEnabled || !_priceService.HasActivePriceManager)
            return 0;

        var entries = await _collectionRepository.GetPricingEntriesAsync().ConfigureAwait(false);
        if (entries.Count == 0)
            return 0;

        var uuids = entries.Select(static e => e.Uuid).Where(static u => !string.IsNullOrEmpty(u)).Distinct(StringComparer.Ordinal).ToArray();
        if (uuids.Length == 0)
            return 0;

        var prices = await _priceService.GetCardPricesBulkAsync(uuids).ConfigureAwait(false);
        var utc = DateTime.UtcNow;
        int n = 0;
        foreach (var e in entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!prices.TryGetValue(e.Uuid, out var p))
                continue;
            var unit = PriceDisplayHelper.GetNumericPrice(p, e.IsFoil, e.IsEtched);
            if (unit <= 0)
                continue;
            await _collectionRepository.SetReferenceBaselineAsync(e.Uuid, unit, utc).ConfigureAwait(false);
            n++;
        }

        return n;
    }

    public Task<bool> IsInCollectionAsync(string cardUuid) => _collectionRepository.IsInCollectionAsync(cardUuid);

    public Task<int> GetQuantityAsync(string cardUuid) => _collectionRepository.GetQuantityAsync(cardUuid);

    public Task<CollectionItem[]> GetCollectionAsync() => _collectionRepository.GetCollectionAsync();

    public Task<CollectionStats> GetCollectionStatsAsync() => _collectionRepository.GetCollectionStatsAsync();

    public async Task ReorderCollectionAsync(IList<string> orderedUuids)
    {
        await _collectionRepository.ReorderAsync(orderedUuids);
        BumpCollectionVersion();
    }

    public async Task ClearCollectionAsync()
    {
        await _collectionRepository.ClearCollectionAsync();
        InvalidateAfterMutation();
    }

    private void InvalidateAfterMutation()
    {
        _priceService.InvalidateCollectionPriceCaches();
        BumpCollectionVersion();
    }

    private void BumpCollectionVersion() => _versionTracker.Bump();
}
