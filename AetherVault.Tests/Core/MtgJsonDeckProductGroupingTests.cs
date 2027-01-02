using AetherVault.Core;
using AetherVault.Models;

namespace AetherVault.Tests.Core;

public class MtgJsonDeckProductGroupingTests
{
    [Fact]
    public void Group_SameTypeAndCode_ShareOneProduct()
    {
        var decks = new[]
        {
            Entry("Necron Dynasties", "Commander Deck", "40K", "2022-10-07"),
            Entry("Tyranid Swarm", "Commander Deck", "40K", "2022-10-07"),
            Entry("Animated Army", "Commander Deck", "BLC", "2024-08-02"),
        };

        var groups = MtgJsonDeckProductGrouping.Group(decks);

        Assert.Equal(2, groups.Count);
        Assert.Equal("Commander Deck · BLC", groups[0].Title);
        Assert.Equal("2024-08-02 · 1 deck", groups[0].Subtitle);
        Assert.Equal(["Animated Army"], groups[0].Select(d => d.Name));
        Assert.Equal("Commander Deck · 40K", groups[1].Title);
        Assert.Equal("2022-10-07 · 2 decks", groups[1].Subtitle);
        Assert.Equal(["Necron Dynasties", "Tyranid Swarm"], groups[1].Select(d => d.Name));
    }

    [Fact]
    public void Group_SameCodeDifferentTypes_StaySeparateProducts()
    {
        var decks = new[]
        {
            Entry("20 Ways to Win", "Commander Deck", "SLD", "2024-01-01"),
            Entry("Secret Drop", "Secret Lair Drop", "SLD", "2024-02-01"),
        };

        var groups = MtgJsonDeckProductGrouping.Group(decks);

        Assert.Equal(2, groups.Count);
        Assert.Contains(groups, g => g.Title == "Secret Lair Drop · SLD");
        Assert.Contains(groups, g => g.Title == "Commander Deck · SLD");
    }

    [Fact]
    public void ProductTitle_MissingMetadata_FallsBackToOtherDecks()
    {
        var entry = new MtgJsonDeckListEntry();

        Assert.Equal("other", MtgJsonDeckProductGrouping.ProductKey(entry));
        Assert.Equal("Other decks", MtgJsonDeckProductGrouping.ProductTitle(entry));
    }

    private static MtgJsonDeckListEntry Entry(string name, string type, string code, string releaseDate) =>
        new()
        {
            Name = name,
            Type = type,
            Code = code,
            ReleaseDate = releaseDate,
            FileName = name.Replace(" ", "")
        };
}
