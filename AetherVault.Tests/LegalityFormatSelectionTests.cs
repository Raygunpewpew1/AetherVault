using AetherVault.Core;
using AetherVault.Services;

namespace AetherVault.Tests;

public class LegalityFormatSelectionTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("all")]
    [InlineData("ALL")]
    public void Parse_EmptyOrAll_ReturnsEveryFormat(string? stored)
    {
        var parsed = LegalityFormatSelection.Parse(stored);

        Assert.Equal(LegalityFormatSelection.AllFormats, parsed);
        Assert.True(LegalityFormatSelection.ShowsAll(parsed));
    }

    [Fact]
    public void Parse_SelectedFormats_KeepsEnumOrder()
    {
        var parsed = LegalityFormatSelection.Parse("Brawl,Standard,Commander");

        Assert.Equal(
            [DeckFormat.Standard, DeckFormat.Commander, DeckFormat.Brawl],
            parsed);
        Assert.False(LegalityFormatSelection.ShowsAll(parsed));
    }

    [Fact]
    public void Parse_UnknownTokens_AreIgnored()
    {
        var parsed = LegalityFormatSelection.Parse("Standard,not-a-format,Commander");

        Assert.Equal([DeckFormat.Standard, DeckFormat.Commander], parsed);
    }

    [Fact]
    public void Parse_OnlyGarbage_FallsBackToAllFormats()
    {
        Assert.Equal(LegalityFormatSelection.AllFormats, LegalityFormatSelection.Parse("nope"));
    }

    [Fact]
    public void Serialize_AllFormats_IsEmpty()
    {
        Assert.Equal("", LegalityFormatSelection.Serialize(LegalityFormatSelection.AllFormats));
    }

    [Fact]
    public void Serialize_Subset_RoundTrips()
    {
        DeckFormat[] selected = [DeckFormat.Standard, DeckFormat.Commander, DeckFormat.Brawl];

        var stored = LegalityFormatSelection.Serialize(selected);
        Assert.Equal("Standard,Commander,Brawl", stored);
        Assert.Equal(selected, LegalityFormatSelection.Parse(stored));
    }

    [Fact]
    public void ButtonLabel_DescribesAllOrCount()
    {
        Assert.Equal("All formats", LegalityFormatSelection.ButtonLabel(LegalityFormatSelection.AllFormats));
        Assert.Equal("3 formats", LegalityFormatSelection.ButtonLabel(
            [DeckFormat.Standard, DeckFormat.Commander, DeckFormat.Brawl]));
    }
}
