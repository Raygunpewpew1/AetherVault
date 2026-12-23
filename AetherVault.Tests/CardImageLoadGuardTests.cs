using AetherVault.Core;

namespace AetherVault.Tests;

public class CardImageLoadGuardTests
{
    [Fact]
    public void IsCurrent_TrueWhenGenerationAndCardMatch()
    {
        Assert.True(CardImageLoadGuard.IsCurrent(3, 3, "abc", "front", "abc", "front"));
    }

    [Fact]
    public void IsCurrent_FalseWhenSwipeAdvancedGeneration()
    {
        Assert.False(CardImageLoadGuard.IsCurrent(3, 4, "abc", "front", "abc", "front"));
    }

    [Fact]
    public void IsCurrent_FalseWhenScryfallIdChanged()
    {
        Assert.False(CardImageLoadGuard.IsCurrent(3, 3, "old", "front", "new", "front"));
    }

    [Fact]
    public void IsCurrent_FalseWhenFaceChanged()
    {
        Assert.False(CardImageLoadGuard.IsCurrent(3, 3, "abc", "front", "abc", "back"));
    }
}
