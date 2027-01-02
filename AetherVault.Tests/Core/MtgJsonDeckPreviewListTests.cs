using AetherVault.Core;
using AetherVault.Models;

namespace AetherVault.Tests.Core;

public class MtgJsonDeckPreviewListTests
{
    [Fact]
    public void Build_GroupsCommanderMainAndSideboard()
    {
        var deck = new MtgJsonDeck
        {
            Commander = [Card("Atraxa, Praetors' Voice", 1)],
            MainBoard = [Card("Sol Ring", 1), Card("Forest", 10), Card("Sol Ring", 1)],
            SideBoard = [Card("Swords to Plowshares", 2)]
        };

        var groups = MtgJsonDeckPreviewList.Build(deck);

        Assert.Equal(["Commander", "Main", "Sideboard"], groups.Select(g => g.Name));
        Assert.Equal("Commander (1)", groups[0].HeaderText);
        Assert.Equal(["Atraxa, Praetors' Voice"], groups[0].Select(l => l.Name));
        Assert.Equal("Main (12)", groups[1].HeaderText);
        Assert.Equal(2, groups[1].Single(l => l.Name == "Sol Ring").Quantity);
        Assert.Equal(10, groups[1].Single(l => l.Name == "Forest").Quantity);
        Assert.Equal(15, MtgJsonDeckPreviewList.TotalCards(deck));
    }

    [Fact]
    public void Build_UsesDisplayCommanderWhenCommanderListIsEmpty()
    {
        var deck = new MtgJsonDeck
        {
            DisplayCommander = [Card("The Ur-Dragon", 1)],
            MainBoard = [Card("Command Tower", 1)]
        };

        var groups = MtgJsonDeckPreviewList.Build(deck);

        Assert.Equal("Commander", groups[0].Name);
        Assert.Equal("The Ur-Dragon", groups[0][0].Name);
    }

    [Fact]
    public void Build_FallsBackToUuidWhenNameMissing()
    {
        var deck = new MtgJsonDeck
        {
            MainBoard = [new MtgJsonDeckCard { Uuid = "abc-123", Count = 3 }]
        };

        var groups = MtgJsonDeckPreviewList.Build(deck);

        Assert.Equal("abc-123", groups[0][0].Name);
        Assert.Equal("3 abc-123", groups[0][0].DisplayText);
    }

    private static MtgJsonDeckCard Card(string name, int count) =>
        new() { Name = name, Count = count, Uuid = name };
}
