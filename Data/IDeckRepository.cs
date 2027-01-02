using AetherVault.Models;

namespace AetherVault.Data;

public interface IDeckRepository
{
    Task<int> CreateDeckAsync(DeckEntity deck);
    Task UpdateDeckAsync(DeckEntity deck);
    Task DeleteDeckAsync(int deckId);
    Task<DeckEntity?> GetDeckAsync(int deckId);
    Task<List<DeckEntity>> GetAllDecksAsync();

    Task AddCardToDeckAsync(DeckCardEntity card);
    Task RemoveCardFromDeckAsync(int deckId, string cardId, string section);
    Task UpdateCardQuantityAsync(int deckId, string cardId, string section, int quantity);
    Task<List<DeckCardEntity>> GetDeckCardsAsync(int deckId);
    Task<int> GetDeckCardCountAsync(int deckId);

    /// <summary>
    /// Decks that claim this printing UUID, with copies summed across sections.
    /// Empty when <paramref name="cardId"/> is blank or unused.
    /// </summary>
    Task<List<DeckCardClaim>> GetDecksClaimingCardAsync(string cardId);

    /// <summary>
    /// Per-UUID claims across all decks for a card list (for example a deck's printings).
    /// Keys are the distinct non-empty requested UUIDs; unused UUIDs map to an empty list.
    /// </summary>
    Task<Dictionary<string, List<DeckCardClaim>>> GetCardAllocationsAsync(IEnumerable<string> cardIds);

    /// <summary>
    /// Applies multiple card row changes in a single transaction. Caller coordinates validation.
    /// </summary>
    Task ApplyMutationsAsync(int deckId, IReadOnlyList<DeckCardPersistenceMutation> mutations);
}
