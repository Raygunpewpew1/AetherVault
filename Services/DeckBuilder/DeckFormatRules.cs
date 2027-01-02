using AetherVault.Core;

namespace AetherVault.Services.DeckBuilder;

/// <summary>Static format → rule lookups for deck building and validation. Do not duplicate these switches in validators.</summary>
public static class DeckFormatRules
{
    /// <summary>Singleton-copy formats (commander identity, max 1 non-basic copy per name).</summary>
    public static bool IsCommanderLike(DeckFormat format) => format.IsCommanderLikeRules();

    /// <summary>Max copies of a non-basic, non-exception card with that name.</summary>
    public static int MaxNonBasicCopies(DeckFormat format) => IsCommanderLike(format) ? 1 : 4;

    /// <summary>Formats that use a 60+ minimum main and 15-card sideboard cap for validation warnings.</summary>
    public static bool UsesConstructedSideboardCap(DeckFormat format) =>
        format is DeckFormat.Standard or DeckFormat.Modern or DeckFormat.Pioneer or DeckFormat.Legacy or DeckFormat.Vintage
            or DeckFormat.Historic or DeckFormat.Timeless;

    /// <summary>Minimum main-deck cards for <see cref="UsesConstructedSideboardCap"/> formats; 0 if not applicable.</summary>
    public static int MinMainDeckCardsForConstructedWarning(DeckFormat format) =>
        UsesConstructedSideboardCap(format) ? DeckValidationConstants.MinMainConstructedDeck : 0;

    public static int CommanderLikeDeckTargetTotal => DeckValidationConstants.CommanderLikeDeckTargetCards;

    public static int MaxConstructedSideboardCards => DeckValidationConstants.MaxConstructedSideboardCards;

    public const string AddToDeckMainSection = "Main";
    public const string AddToDeckSideboardSection = "Sideboard";
    public const string AddToDeckCommanderSection = "Commander";

    private static readonly string[] ConstructedAddToDeckSections =
        [AddToDeckMainSection, AddToDeckSideboardSection];

    private static readonly string[] CommanderZoneAddToDeckSections =
        [AddToDeckMainSection, AddToDeckSideboardSection, AddToDeckCommanderSection];

    /// <summary>Sections offered when adding a card to a deck of this format.</summary>
    public static IReadOnlyList<string> AddToDeckSections(DeckFormat format) =>
        format.UsesCommanderZone() ? CommanderZoneAddToDeckSections : ConstructedAddToDeckSections;

    /// <summary>
    /// Keeps <paramref name="requested"/> when that section exists for the format;
    /// otherwise falls back to Main.
    /// </summary>
    public static string ResolveAddToDeckSection(string? requested, DeckFormat format)
    {
        var available = AddToDeckSections(format);
        if (!string.IsNullOrWhiteSpace(requested))
        {
            foreach (var section in available)
            {
                if (string.Equals(section, requested, StringComparison.OrdinalIgnoreCase))
                    return section;
            }
        }

        return AddToDeckMainSection;
    }
}
