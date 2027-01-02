using AetherVault.Services;

namespace AetherVault.Tests;

/// <summary>
/// Price work may start only after startup allows it, and never while the card catalog is updating.
/// </summary>
public class CatalogUpdateGateTests
{
    [Fact]
    public void CanStartPrices_IsFalseUntilStartupIsAllowed()
    {
        var gate = new CatalogUpdateGate();

        Assert.False(gate.CanStartPrices);

        Assert.True(gate.TryAllowPriceStartup());
        Assert.True(gate.CanStartPrices);
    }

    [Fact]
    public void BeginMtgDatabaseUpdate_BlocksPriceStartupEvenIfPreviouslyAllowed()
    {
        var gate = new CatalogUpdateGate();
        Assert.True(gate.TryAllowPriceStartup());

        gate.BeginMtgDatabaseUpdate();

        Assert.True(gate.MtgDatabaseUpdating);
        Assert.False(gate.PriceStartupAllowed);
        Assert.False(gate.CanStartPrices);
        Assert.False(gate.TryAllowPriceStartup());
        Assert.False(gate.CanStartPrices);
    }

    [Fact]
    public void MarkMtgDatabaseReady_DoesNotAllowPricesUntilStartupIsAllowedAgain()
    {
        var gate = new CatalogUpdateGate();
        Assert.True(gate.TryAllowPriceStartup());
        gate.BeginMtgDatabaseUpdate();

        gate.MarkMtgDatabaseReady();

        Assert.False(gate.MtgDatabaseUpdating);
        Assert.False(gate.CanStartPrices);
        Assert.True(gate.TryAllowPriceStartup());
        Assert.True(gate.CanStartPrices);
    }
}
