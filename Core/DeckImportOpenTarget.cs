using AetherVault.Services.ImportExport;

namespace AetherVault.Core;

/// <summary>Which newly imported deck the hub should open.</summary>
public static class DeckImportOpenTarget
{
    /// <summary>
    /// Opens the first created deck after a successful import.
    /// Returns null when nothing was imported.
    /// </summary>
    public static int? FromResult(DeckImportResult result)
    {
        if (result.ImportedDecks <= 0)
            return null;

        foreach (int id in result.ImportedDeckIds)
        {
            if (id > 0)
                return id;
        }

        return null;
    }
}
