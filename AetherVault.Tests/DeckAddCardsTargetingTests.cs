using AetherVault.Core;

namespace AetherVault.Tests;

public class DeckAddCardsTargetingTests
{
    [Theory]
    [InlineData(true, true, DeckAddCardsTargeting.CommanderSectionIndex)]
    [InlineData(true, false, DeckAddCardsTargeting.MainSectionIndex)]
    [InlineData(false, true, DeckAddCardsTargeting.MainSectionIndex)]
    [InlineData(false, false, DeckAddCardsTargeting.MainSectionIndex)]
    public void ResolveOpenTargetSection_CommanderZoneWithoutCommander_TargetsCommander(
        bool usesCommanderZone,
        bool hasNoCommander,
        int expected)
    {
        Assert.Equal(
            expected,
            DeckAddCardsTargeting.ResolveOpenTargetSection(usesCommanderZone, hasNoCommander));
    }

    [Theory]
    [InlineData(0, false, false)]
    [InlineData(1, false, true)]
    [InlineData(0, true, true)]
    [InlineData(3, true, true)]
    public void ShouldShowFindInDeck_HidesUntilCardsExist_KeepsFilterClearable(
        int combinedDeckGroupCount,
        bool hasActiveDeckListFilter,
        bool expected)
    {
        Assert.Equal(
            expected,
            DeckAddCardsTargeting.ShouldShowFindInDeck(combinedDeckGroupCount, hasActiveDeckListFilter));
    }

    [Theory]
    [InlineData(true, true, true, true)]
    [InlineData(true, true, false, false)]
    [InlineData(true, false, true, false)]
    [InlineData(false, true, true, false)]
    public void ShouldChooseCommanderFirst_OnlyEmptyCommanderZoneWithoutCommander(
        bool usesCommanderZone,
        bool hasNoCommander,
        bool deckListIsEmpty,
        bool expected)
    {
        Assert.Equal(
            expected,
            DeckAddCardsTargeting.ShouldChooseCommanderFirst(
                usesCommanderZone, hasNoCommander, deckListIsEmpty));
    }

    [Fact]
    public void CreateCommanderSearchOptions_RestrictsToCommanderLegalCards()
    {
        var options = DeckAddCardsTargeting.CreateCommanderSearchOptions();

        Assert.True(options.CommanderOnly);
        Assert.True(options.PrimarySideOnly);
        Assert.False(options.UseLegalFormat);
    }
}
