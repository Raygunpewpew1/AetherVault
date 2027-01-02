namespace AetherVault.Core;

/// <summary>
/// Commander-first add-cards targeting: which deck section the editor opens,
/// when Find in deck is useful, and the search options for legal commanders.
/// </summary>
public static class DeckAddCardsTargeting
{
    public const int CommanderSectionIndex = 0;
    public const int MainSectionIndex = 1;
    public const int SideboardSectionIndex = 2;

    /// <summary>
    /// FAB and empty-deck CTA: commander slot when a commander-zone deck has no commander yet.
    /// </summary>
    public static int ResolveOpenTargetSection(bool usesCommanderZone, bool hasNoCommander) =>
        usesCommanderZone && hasNoCommander ? CommanderSectionIndex : MainSectionIndex;

    /// <summary>
    /// Find in deck is useful after the list has cards. Keep it visible while a filter is active
    /// so a no-match query can still be cleared.
    /// </summary>
    public static bool ShouldShowFindInDeck(int combinedDeckGroupCount, bool hasActiveDeckListFilter) =>
        hasActiveDeckListFilter || combinedDeckGroupCount > 0;

    /// <summary>Empty commander-zone deck should lead with Choose a commander.</summary>
    public static bool ShouldChooseCommanderFirst(bool usesCommanderZone, bool hasNoCommander, bool deckListIsEmpty) =>
        deckListIsEmpty && usesCommanderZone && hasNoCommander;

    /// <summary>Restrict add-cards search to cards that can be a commander.</summary>
    public static SearchOptions CreateCommanderSearchOptions()
    {
        var options = SearchOptions.Default();
        options.CommanderOnly = true;
        return options;
    }
}
