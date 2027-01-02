using AetherVault.Core;
using AetherVault.Data;
using AetherVault.Models;
using AetherVault.Services.DeckBuilder;

namespace AetherVault.Services;

/// <summary>
/// Card lookup and search helpers used by the UI. Query construction for option-based search lives here.
/// </summary>
public interface ICardSearchService
{
    Task<Card[]> SearchCardsAsync(string nameFilter, int limit = 25);
    Task<Card[]> SearchByNameAsync(string name, int limit = 25);
    Task<Card[]> SearchByTypeAsync(string cardType, int limit = 25);
    Task<Card[]> SearchByColorsAsync(string colors, int limit = 25);
    Task<Card[]> SearchInCollectionAsync(string nameFilter = "", int limit = 0);

    Task<Card[]> SearchCardsWithOptionsAsync(
        SearchOptions options,
        string? nameContains,
        bool inCollectionOnly,
        int limit,
        bool restrictToDeckLegalFormat,
        DeckFormat deckFormat);

    MtgSearchHelper CreateSearchHelper();
    Task<IReadOnlyList<SetInfo>> GetAllSetsAsync();
    Task<IReadOnlyList<SetBrowseRow>> GetSetsBrowseAsync();
    Task<Card[]> ExecuteSearchAsync(MtgSearchHelper searchHelper);
    Task<(Card[] results, int totalCount)> ExecuteSearchWithResultTotalAsync(MtgSearchHelper searchHelper);
    Task<int> CountAdvancedAsync(MtgSearchHelper searchHelper);

    Task<Card[]> GetDeckSuggestionsAsync(
        DeckEntity deck,
        CommanderArchetype archetype,
        Card? commanderCard,
        IReadOnlyList<DeckCardEntity> deckEntities,
        IReadOnlyDictionary<string, Card> cardMap,
        DeckStats deckStats,
        DeckCohesionProfile cohesionProfile,
        bool collectionOnly,
        int maxResults = 40,
        CancellationToken cancellationToken = default);

    Task<Card> GetCardDetailsAsync(string uuid);
    Task<IReadOnlyList<OtherPrintingSummary>> GetOtherPrintingsAsync(string oracleId, string currentUuid);
    Task<Card> GetCardWithLegalitiesAsync(string uuid);
    Task<Card> GetCardWithRulingsAsync(string uuid);
    Task<CardRuling[]> GetCardRulingsAsync(string uuid);
    Task<Card[]> GetFullCardPackageAsync(string uuid);
}
