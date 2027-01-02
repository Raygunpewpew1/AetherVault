namespace AetherVault.Models;

/// <summary>
/// Copies of one printing UUID claimed by a single deck.
/// Quantities are summed across sections (commander + main, main + sideboard, and so on).
/// </summary>
public sealed class DeckCardClaim
{
    public int DeckId { get; set; }
    public string DeckName { get; set; } = "";
    public string CardId { get; set; } = "";
    public int Quantity { get; set; }
}
