using AetherVault.Models;

namespace AetherVault.Services;

/// <summary>
/// User collection mutations, queries, and the collection version used to invalidate caches.
/// </summary>
public interface ICollectionService
{
    int CollectionVersion { get; }

    event Action? CollectionChanged;

    Task AddCardToCollectionAsync(string cardUuid, int quantity = 1, bool isFoil = false, bool isEtched = false);
    Task AddCardsToCollectionBulkAsync(IEnumerable<(string cardUUID, int quantity, bool isFoil, bool isEtched)> cards);
    Task RemoveCardFromCollectionAsync(string cardUuid);
    Task UpdateCardQuantityAsync(string cardUuid, int quantity, bool isFoil = false, bool isEtched = false);
    Task<int> RecaptureAllCollectionPriceBaselinesAsync(CancellationToken cancellationToken = default);

    Task<bool> IsInCollectionAsync(string cardUuid);
    Task<int> GetQuantityAsync(string cardUuid);
    Task<CollectionItem[]> GetCollectionAsync();
    Task<CollectionStats> GetCollectionStatsAsync();
    Task ReorderCollectionAsync(IList<string> orderedUuids);
    Task ClearCollectionAsync();
}
