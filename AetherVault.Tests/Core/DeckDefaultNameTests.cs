using AetherVault.Core;

namespace AetherVault.Tests.Core;

public class DeckDefaultNameTests
{
    [Theory]
    [InlineData(0, "Deck 1")]
    [InlineData(2, "Deck 3")]
    [InlineData(48, "Deck 49")]
    public void FromDeckCount_UsesNextNumber(int existingDeckCount, string expected)
    {
        Assert.Equal(expected, DeckDefaultName.FromDeckCount(existingDeckCount));
    }

    [Fact]
    public void FromDeckCount_NegativeCount_TreatsAsZero()
    {
        Assert.Equal("Deck 1", DeckDefaultName.FromDeckCount(-3));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Resolve_EmptyName_UsesDefaultFromCount(string? typedName)
    {
        Assert.Equal("Deck 3", DeckDefaultName.Resolve(typedName, existingDeckCount: 2));
    }

    [Fact]
    public void Resolve_TypedName_KeepsTrimmedCustomName()
    {
        Assert.Equal("Atraxa Superfriends", DeckDefaultName.Resolve("  Atraxa Superfriends  ", existingDeckCount: 2));
    }
}
