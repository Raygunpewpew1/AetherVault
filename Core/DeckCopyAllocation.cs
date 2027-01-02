using AetherVault.Models;

namespace AetherVault.Core;

/// <summary>
/// Owned / claimed-elsewhere / free copies of one printing UUID, from this deck's point of view.
/// Match is by printing UUID. Quantities from <see cref="DeckCardClaim"/> are already summed across sections.
/// </summary>
public readonly record struct DeckCopyAllocation(int Owned, int ClaimedHere, int ClaimedElsewhere)
{
    /// <summary>Copies claimed by this deck plus every other deck.</summary>
    public int ClaimedTotal => ClaimedHere + ClaimedElsewhere;

    /// <summary>Copies not claimed by any deck. Zero when over-allocated.</summary>
    public int Free => Math.Max(0, Owned - ClaimedTotal);

    /// <summary>True when claimed copies across all decks exceed owned copies.</summary>
    public bool IsOverAllocated => ClaimedTotal > Owned;

    /// <summary>
    /// Compact deck-row label: owned / claimed elsewhere / free.
    /// Unowned printings stay <c>Not owned</c>; elsewhere is omitted when no other deck claims the UUID.
    /// </summary>
    public string RowLabel
    {
        get
        {
            if (Owned <= 0)
                return "Not owned";

            return ClaimedElsewhere > 0
                ? $"{Owned} owned · {ClaimedElsewhere} elsewhere · {Free} free"
                : $"{Owned} owned · {Free} free";
        }
    }
}

/// <summary>Pure allocation math for deck-row copy labels. Stateless and later unit-testable.</summary>
public static class DeckCopyAllocationMath
{
    public static DeckCopyAllocation FromCounts(int owned, int claimedHere, int claimedElsewhere) =>
        new(Math.Max(0, owned), Math.Max(0, claimedHere), Math.Max(0, claimedElsewhere));

    /// <summary>
    /// Splits per-deck claims for one printing UUID.
    /// Pass <paramref name="claimedHereOverride"/> after a local quantity edit so this deck's live total is used
    /// while other decks stay at the last loaded claim.
    /// </summary>
    public static DeckCopyAllocation FromClaims(
        int owned,
        int currentDeckId,
        IReadOnlyList<DeckCardClaim>? claims,
        int? claimedHereOverride = null)
    {
        int claimedHere = 0;
        int claimedElsewhere = 0;
        if (claims != null)
        {
            foreach (var claim in claims)
            {
                if (claim.Quantity <= 0)
                    continue;
                if (claim.DeckId == currentDeckId)
                    claimedHere += claim.Quantity;
                else
                    claimedElsewhere += claim.Quantity;
            }
        }

        if (claimedHereOverride is int here)
            claimedHere = here;

        return FromCounts(owned, claimedHere, claimedElsewhere);
    }
}
