using AetherVault.Core;
using AetherVault.Services.DeckBuilder;

namespace AetherVault.Tests;

public class AddToDeckSectionsTests
{
    [Theory]
    [InlineData(DeckFormat.Commander)]
    [InlineData(DeckFormat.Brawl)]
    [InlineData(DeckFormat.PauperCommander)]
    [InlineData(DeckFormat.Oathbreaker)]
    [InlineData(DeckFormat.StandardBrawl)]
    public void AddToDeckSections_CommanderZoneFormats_IncludeCommander(DeckFormat format)
    {
        Assert.Equal(
            [
                DeckFormatRules.AddToDeckMainSection,
                DeckFormatRules.AddToDeckSideboardSection,
                DeckFormatRules.AddToDeckCommanderSection
            ],
            DeckFormatRules.AddToDeckSections(format));
    }

    [Theory]
    [InlineData(DeckFormat.Standard)]
    [InlineData(DeckFormat.Modern)]
    [InlineData(DeckFormat.Pioneer)]
    [InlineData(DeckFormat.Pauper)]
    [InlineData(DeckFormat.Duel)]
    public void AddToDeckSections_FormatsWithoutCommanderZone_HideCommander(DeckFormat format)
    {
        Assert.Equal(
            [
                DeckFormatRules.AddToDeckMainSection,
                DeckFormatRules.AddToDeckSideboardSection
            ],
            DeckFormatRules.AddToDeckSections(format));
        Assert.DoesNotContain(
            DeckFormatRules.AddToDeckCommanderSection,
            DeckFormatRules.AddToDeckSections(format));
    }

    [Fact]
    public void ResolveAddToDeckSection_KeepsCommanderOnCommanderZoneDeck()
    {
        Assert.Equal(
            DeckFormatRules.AddToDeckCommanderSection,
            DeckFormatRules.ResolveAddToDeckSection("Commander", DeckFormat.Commander));
    }

    [Fact]
    public void ResolveAddToDeckSection_DropsCommanderWhenDeckHasNoCommanderZone()
    {
        Assert.Equal(
            DeckFormatRules.AddToDeckMainSection,
            DeckFormatRules.ResolveAddToDeckSection("Commander", DeckFormat.Standard));
    }

    [Fact]
    public void ResolveAddToDeckSection_KeepsSideboardOnConstructedDeck()
    {
        Assert.Equal(
            DeckFormatRules.AddToDeckSideboardSection,
            DeckFormatRules.ResolveAddToDeckSection("sideboard", DeckFormat.Modern));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Maybeboard")]
    public void ResolveAddToDeckSection_UnknownOrEmpty_FallsBackToMain(string? requested)
    {
        Assert.Equal(
            DeckFormatRules.AddToDeckMainSection,
            DeckFormatRules.ResolveAddToDeckSection(requested, DeckFormat.Commander));
    }
}
