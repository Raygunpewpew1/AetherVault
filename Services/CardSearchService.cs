using AetherVault.Core;
using AetherVault.Data;
using AetherVault.Models;
using AetherVault.Services.DeckBuilder;

namespace AetherVault.Services;

/// <summary>
/// Builds card searches and forwards lookups to <see cref="ICardRepository"/>.
/// </summary>
public sealed class CardSearchService : ICardSearchService
{
    private readonly ICardRepository _cardRepository;

    public CardSearchService(ICardRepository cardRepository)
    {
        _cardRepository = cardRepository;
    }

    public Task<Card[]> SearchCardsAsync(string nameFilter, int limit = 25) =>
        _cardRepository.SearchCardsAsync(nameFilter, limit);

    public async Task<Card[]> SearchByNameAsync(string name, int limit = 25)
    {
        var helper = _cardRepository.CreateSearchHelper();
        helper.SearchCards()
            .WhereNameContains(name)
            .WherePrimarySideOnly()
            .OrderBy("c.name")
            .Limit(limit);
        return await _cardRepository.SearchAdvancedAsync(helper);
    }

    public async Task<Card[]> SearchByTypeAsync(string cardType, int limit = 25)
    {
        var helper = _cardRepository.CreateSearchHelper();
        helper.SearchCards()
            .WhereType(cardType)
            .WherePrimarySideOnly()
            .OrderBy("c.name")
            .Limit(limit);
        return await _cardRepository.SearchAdvancedAsync(helper);
    }

    public async Task<Card[]> SearchByColorsAsync(string colors, int limit = 25)
    {
        var helper = _cardRepository.CreateSearchHelper();
        helper.SearchCards()
            .WhereColors(colors)
            .WherePrimarySideOnly()
            .OrderBy("c.name")
            .Limit(limit);
        return await _cardRepository.SearchAdvancedAsync(helper);
    }

    public async Task<Card[]> SearchInCollectionAsync(string nameFilter = "", int limit = 0)
    {
        var helper = _cardRepository.CreateSearchHelper();
        helper.SearchMyCollection();
        if (!string.IsNullOrEmpty(nameFilter))
            helper.WhereNameContains(nameFilter);
        helper.OrderBy("c.name");
        if (limit > 0)
            helper.Limit(limit);
        return await _cardRepository.SearchAdvancedAsync(helper);
    }

    public async Task<Card[]> SearchCardsWithOptionsAsync(
        SearchOptions options,
        string? nameContains,
        bool inCollectionOnly,
        int limit,
        bool restrictToDeckLegalFormat,
        DeckFormat deckFormat)
    {
        var opt = options.Clone();
        if (restrictToDeckLegalFormat)
        {
            opt.UseLegalFormat = true;
            opt.LegalFormat = deckFormat;
        }

        var helper = _cardRepository.CreateSearchHelper();
        if (inCollectionOnly)
            helper.SearchMyCollection();
        else
            helper.SearchCards();

        SearchOptionsApplier.Apply(helper, opt);

        if (!string.IsNullOrWhiteSpace(nameContains))
            helper.WhereNameContains(nameContains.Trim());

        helper.OrderBy("c.name");
        if (limit > 0)
            helper.Limit(limit);
        return await _cardRepository.SearchAdvancedAsync(helper);
    }

    public MtgSearchHelper CreateSearchHelper() => _cardRepository.CreateSearchHelper();

    public Task<IReadOnlyList<SetInfo>> GetAllSetsAsync() => _cardRepository.GetAllSetsAsync();

    public Task<IReadOnlyList<SetBrowseRow>> GetSetsBrowseAsync() => _cardRepository.GetSetsBrowseAsync();

    public Task<Card[]> ExecuteSearchAsync(MtgSearchHelper searchHelper) =>
        _cardRepository.SearchAdvancedAsync(searchHelper);

    public Task<(Card[] results, int totalCount)> ExecuteSearchWithResultTotalAsync(MtgSearchHelper searchHelper) =>
        _cardRepository.SearchAdvancedWithResultTotalAsync(searchHelper);

    public Task<int> CountAdvancedAsync(MtgSearchHelper searchHelper) =>
        _cardRepository.CountAdvancedAsync(searchHelper);

    public Task<Card[]> GetDeckSuggestionsAsync(
        DeckEntity deck,
        CommanderArchetype archetype,
        Card? commanderCard,
        IReadOnlyList<DeckCardEntity> deckEntities,
        IReadOnlyDictionary<string, Card> cardMap,
        DeckStats deckStats,
        DeckCohesionProfile cohesionProfile,
        bool collectionOnly,
        int maxResults = 40,
        CancellationToken cancellationToken = default) =>
        DeckSuggestionService.GetSuggestionsAsync(
            _cardRepository,
            deck,
            archetype,
            commanderCard,
            deckEntities,
            cardMap,
            deckStats,
            cohesionProfile,
            collectionOnly,
            maxResults,
            cancellationToken);

    public Task<Card> GetCardDetailsAsync(string uuid) => _cardRepository.GetCardDetailsAsync(uuid);

    public Task<IReadOnlyList<OtherPrintingSummary>> GetOtherPrintingsAsync(string oracleId, string currentUuid) =>
        _cardRepository.GetOtherPrintingsByOracleIdAsync(oracleId, currentUuid);

    public Task<Card> GetCardWithLegalitiesAsync(string uuid) => _cardRepository.GetCardWithLegalitiesAsync(uuid);

    public Task<Card> GetCardWithRulingsAsync(string uuid) => _cardRepository.GetCardWithRulingsAsync(uuid);

    public Task<CardRuling[]> GetCardRulingsAsync(string uuid) => _cardRepository.GetCardRulingsAsync(uuid);

    public Task<Card[]> GetFullCardPackageAsync(string uuid) => _cardRepository.GetFullCardPackageAsync(uuid);
}
