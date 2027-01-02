using AetherVault.Core;
using AetherVault.Models;

namespace AetherVault.Tests.Core;

public class DeckCopyAllocationMathTests
{
    private const int CurrentDeckId = 10;
    private const int OtherDeckId = 20;

    [Fact]
    public void FromCounts_OneCopyInTwoDecks_IsOverAllocatedWithNoFree()
    {
        var allocation = DeckCopyAllocationMath.FromCounts(owned: 1, claimedHere: 1, claimedElsewhere: 1);

        Assert.Equal(1, allocation.Owned);
        Assert.Equal(1, allocation.ClaimedHere);
        Assert.Equal(1, allocation.ClaimedElsewhere);
        Assert.Equal(2, allocation.ClaimedTotal);
        Assert.Equal(0, allocation.Free);
        Assert.True(allocation.IsOverAllocated);
        Assert.Equal("1 owned · 1 elsewhere · 0 free", allocation.RowLabel);
    }

    [Fact]
    public void FromCounts_TwoCopiesInOneDeck_UsesBothCopiesAndLeavesNoneFree()
    {
        var allocation = DeckCopyAllocationMath.FromCounts(owned: 2, claimedHere: 2, claimedElsewhere: 0);

        Assert.Equal(2, allocation.Owned);
        Assert.Equal(2, allocation.ClaimedHere);
        Assert.Equal(0, allocation.ClaimedElsewhere);
        Assert.Equal(2, allocation.ClaimedTotal);
        Assert.Equal(0, allocation.Free);
        Assert.False(allocation.IsOverAllocated);
        Assert.Equal("2 owned · 0 free", allocation.RowLabel);
    }

    [Fact]
    public void FromClaims_CommanderPlusMain_SumsThisDeckAcrossSections()
    {
        // Repository claims are already summed across sections; the helper still
        // adds same-deck rows so commander + main cannot hide a second claim.
        var claims = new[]
        {
            Claim(CurrentDeckId, "Atraxa", quantity: 1),
            Claim(CurrentDeckId, "Atraxa", quantity: 1)
        };

        var allocation = DeckCopyAllocationMath.FromClaims(owned: 2, CurrentDeckId, claims);

        Assert.Equal(2, allocation.ClaimedHere);
        Assert.Equal(0, allocation.ClaimedElsewhere);
        Assert.Equal(2, allocation.ClaimedTotal);
        Assert.Equal(0, allocation.Free);
        Assert.False(allocation.IsOverAllocated);
        Assert.Equal("2 owned · 0 free", allocation.RowLabel);
    }

    [Fact]
    public void FromClaims_CommanderPlusMain_OverAllocatesWhenOnlyOneCopyOwned()
    {
        var claims = new[] { Claim(CurrentDeckId, "Atraxa", quantity: 2) };

        var allocation = DeckCopyAllocationMath.FromClaims(owned: 1, CurrentDeckId, claims);

        Assert.Equal(2, allocation.ClaimedHere);
        Assert.Equal(2, allocation.ClaimedTotal);
        Assert.Equal(0, allocation.Free);
        Assert.True(allocation.IsOverAllocated);
        Assert.Equal("1 owned · 0 free", allocation.RowLabel);
    }

    [Fact]
    public void FromCounts_UnownedPrinting_ShowsNotOwned()
    {
        var allocation = DeckCopyAllocationMath.FromCounts(owned: 0, claimedHere: 0, claimedElsewhere: 0);

        Assert.Equal(0, allocation.Owned);
        Assert.Equal(0, allocation.Free);
        Assert.False(allocation.IsOverAllocated);
        Assert.Equal("Not owned", allocation.RowLabel);
    }

    [Fact]
    public void FromCounts_UnownedPrintingClaimedByThisDeck_IsOverAllocated()
    {
        var allocation = DeckCopyAllocationMath.FromCounts(owned: 0, claimedHere: 1, claimedElsewhere: 0);

        Assert.Equal(1, allocation.ClaimedTotal);
        Assert.Equal(0, allocation.Free);
        Assert.True(allocation.IsOverAllocated);
        Assert.Equal("Not owned", allocation.RowLabel);
    }

    [Fact]
    public void FromCounts_OwnedWithSpareCopies_ReportsFree()
    {
        var allocation = DeckCopyAllocationMath.FromCounts(owned: 3, claimedHere: 1, claimedElsewhere: 0);

        Assert.Equal(1, allocation.ClaimedTotal);
        Assert.Equal(2, allocation.Free);
        Assert.False(allocation.IsOverAllocated);
        Assert.Equal("3 owned · 2 free", allocation.RowLabel);
    }

    [Fact]
    public void FromCounts_OwnedWithElsewhereClaimsAndSpares_ReportsElsewhereAndFree()
    {
        var allocation = DeckCopyAllocationMath.FromCounts(owned: 3, claimedHere: 1, claimedElsewhere: 1);

        Assert.Equal(2, allocation.ClaimedTotal);
        Assert.Equal(1, allocation.Free);
        Assert.False(allocation.IsOverAllocated);
        Assert.Equal("3 owned · 1 elsewhere · 1 free", allocation.RowLabel);
    }

    [Fact]
    public void FromCounts_ClaimedTotalEqualsOwned_IsNotOverAllocated()
    {
        var allocation = DeckCopyAllocationMath.FromCounts(owned: 2, claimedHere: 1, claimedElsewhere: 1);

        Assert.Equal(2, allocation.ClaimedTotal);
        Assert.Equal(0, allocation.Free);
        Assert.False(allocation.IsOverAllocated);
        Assert.Equal("2 owned · 1 elsewhere · 0 free", allocation.RowLabel);
    }

    [Fact]
    public void FromClaims_OneCopyInTwoDecks_SplitsHereAndElsewhere()
    {
        var claims = new[]
        {
            Claim(CurrentDeckId, "Sol Ring", quantity: 1),
            Claim(OtherDeckId, "Other Atraxa", quantity: 1)
        };

        var allocation = DeckCopyAllocationMath.FromClaims(owned: 1, CurrentDeckId, claims);

        Assert.Equal(1, allocation.ClaimedHere);
        Assert.Equal(1, allocation.ClaimedElsewhere);
        Assert.Equal(2, allocation.ClaimedTotal);
        Assert.Equal(0, allocation.Free);
        Assert.True(allocation.IsOverAllocated);
        Assert.Equal("1 owned · 1 elsewhere · 0 free", allocation.RowLabel);
    }

    [Fact]
    public void FromClaims_TwoCopiesInOneDeck_LeavesNoneFree()
    {
        var claims = new[] { Claim(CurrentDeckId, "Sol Ring", quantity: 2) };

        var allocation = DeckCopyAllocationMath.FromClaims(owned: 2, CurrentDeckId, claims);

        Assert.Equal(2, allocation.ClaimedHere);
        Assert.Equal(0, allocation.ClaimedElsewhere);
        Assert.Equal(0, allocation.Free);
        Assert.False(allocation.IsOverAllocated);
        Assert.Equal("2 owned · 0 free", allocation.RowLabel);
    }

    [Fact]
    public void FromClaims_NullClaims_TreatsPrintingAsUnclaimed()
    {
        var allocation = DeckCopyAllocationMath.FromClaims(owned: 2, CurrentDeckId, claims: null);

        Assert.Equal(0, allocation.ClaimedHere);
        Assert.Equal(0, allocation.ClaimedElsewhere);
        Assert.Equal(2, allocation.Free);
        Assert.False(allocation.IsOverAllocated);
        Assert.Equal("2 owned · 2 free", allocation.RowLabel);
    }

    [Fact]
    public void FromClaims_SkipsNonPositiveQuantities()
    {
        var claims = new[]
        {
            Claim(CurrentDeckId, "Sol Ring", quantity: 0),
            Claim(OtherDeckId, "Other Atraxa", quantity: -1),
            Claim(OtherDeckId, "Other Atraxa", quantity: 1)
        };

        var allocation = DeckCopyAllocationMath.FromClaims(owned: 2, CurrentDeckId, claims);

        Assert.Equal(0, allocation.ClaimedHere);
        Assert.Equal(1, allocation.ClaimedElsewhere);
        Assert.Equal(1, allocation.Free);
        Assert.Equal("2 owned · 1 elsewhere · 1 free", allocation.RowLabel);
    }

    [Fact]
    public void FromClaims_ClaimedHereOverride_UsesLiveQuantityAndKeepsElsewhere()
    {
        var claims = new[]
        {
            Claim(CurrentDeckId, "Sol Ring", quantity: 1),
            Claim(OtherDeckId, "Other Atraxa", quantity: 1)
        };

        var allocation = DeckCopyAllocationMath.FromClaims(
            owned: 3,
            CurrentDeckId,
            claims,
            claimedHereOverride: 2);

        Assert.Equal(2, allocation.ClaimedHere);
        Assert.Equal(1, allocation.ClaimedElsewhere);
        Assert.Equal(3, allocation.ClaimedTotal);
        Assert.Equal(0, allocation.Free);
        Assert.False(allocation.IsOverAllocated);
        Assert.Equal("3 owned · 1 elsewhere · 0 free", allocation.RowLabel);
    }

    [Fact]
    public void FromCounts_NegativeInputs_ClampToZero()
    {
        var allocation = DeckCopyAllocationMath.FromCounts(owned: -2, claimedHere: -1, claimedElsewhere: -3);

        Assert.Equal(0, allocation.Owned);
        Assert.Equal(0, allocation.ClaimedHere);
        Assert.Equal(0, allocation.ClaimedElsewhere);
        Assert.Equal(0, allocation.ClaimedTotal);
        Assert.Equal(0, allocation.Free);
        Assert.False(allocation.IsOverAllocated);
        Assert.Equal("Not owned", allocation.RowLabel);
    }

    private static DeckCardClaim Claim(int deckId, string deckName, int quantity) =>
        new()
        {
            DeckId = deckId,
            DeckName = deckName,
            CardId = "sol-ring-uuid",
            Quantity = quantity
        };
}
