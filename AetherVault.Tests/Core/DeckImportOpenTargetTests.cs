using AetherVault.Core;
using AetherVault.Services.ImportExport;

namespace AetherVault.Tests.Core;

public class DeckImportOpenTargetTests
{
    [Fact]
    public void FromResult_NoImportedDecks_ReturnsNull()
    {
        var result = new DeckImportResult { ImportedDecks = 0, ImportedDeckIds = [12] };

        Assert.Null(DeckImportOpenTarget.FromResult(result));
    }

    [Fact]
    public void FromResult_CreatedDeck_ReturnsFirstPositiveId()
    {
        var result = new DeckImportResult
        {
            ImportedDecks = 2,
            ImportedDeckIds = [0, 41, 42]
        };

        Assert.Equal(41, DeckImportOpenTarget.FromResult(result));
    }

    [Fact]
    public void FromResult_ImportedCountWithoutIds_ReturnsNull()
    {
        var result = new DeckImportResult { ImportedDecks = 1 };

        Assert.Null(DeckImportOpenTarget.FromResult(result));
    }
}
