using System.Text;

namespace AetherVault.Services.ImportExport;

/// <summary>User-facing import summaries (status line + optional detail dialog listing problems).</summary>
public static class ImportSummaryFormatter
{
    private const int MaxListedItems = 12;

    public static string DeckStatusLine(DeckImportResult r, bool intoExistingDeck)
    {
        if (r.ImportedDecks == 0 && r.ImportedCards == 0)
            return r.Errors.Count > 0 ? $"Import failed: {r.Errors[0]}" : "Nothing was imported.";

        var head = intoExistingDeck
            ? $"Added {r.ImportedCards} card{Plural(r.ImportedCards)}"
            : $"Imported {r.ImportedDecks} deck{Plural(r.ImportedDecks)} ({r.ImportedCards} cards)";

        int problems = r.UnresolvedCards.Count + r.Errors.Count;
        return problems == 0 ? head + "." : $"{head} — {problems} card{Plural(problems)} {Need(problems)} attention.";
    }

    /// <summary>Returns null when there is nothing worth a dialog.</summary>
    public static string? DeckDetails(DeckImportResult r)
    {
        if (!r.HasProblems && r.SkippedCards == 0 && r.Warnings.Count == 0)
            return null;

        var sb = new StringBuilder();
        AppendList(sb, "Not found in the card database:", r.UnresolvedCards);
        AppendList(sb, "Could not add:", r.Errors);
        AppendList(sb, "Notes:", r.Warnings);
        if (r.SkippedCards > 0)
            sb.AppendLine($"Skipped {r.SkippedCards} maybeboard/token line{Plural(r.SkippedCards)}.");
        if (r.UnresolvedCards.Count > 0)
            sb.AppendLine().Append("Check spelling, or update the card database in Settings if these are new cards.");
        return sb.ToString().TrimEnd();
    }

    public static string CollectionStatusLine(ImportResult r)
    {
        if (r.SuccessCount == 0)
            return r.Errors.Count > 0 ? $"Import failed: {r.Errors[0]}" : "Nothing was imported.";

        var head = $"Added {r.SuccessCount} card{Plural(r.SuccessCount)} ({r.TotalCards} copies)";
        return r.Errors.Count == 0 ? head + "." : $"{head} — {r.Errors.Count} row{Plural(r.Errors.Count)} {Need(r.Errors.Count)} attention.";
    }

    public static string? CollectionDetails(ImportResult r)
    {
        if (r.Errors.Count == 0)
            return null;

        var sb = new StringBuilder();
        AppendList(sb, "These rows were not imported:", r.Errors);
        sb.AppendLine().Append("Check spelling or set codes, or update the card database in Settings if these are new cards.");
        return sb.ToString().TrimEnd();
    }

    private static void AppendList(StringBuilder sb, string title, List<string> items)
    {
        if (items.Count == 0) return;
        if (sb.Length > 0) sb.AppendLine();
        sb.AppendLine(title);
        for (int i = 0; i < items.Count && i < MaxListedItems; i++)
            sb.Append("• ").AppendLine(items[i]);
        if (items.Count > MaxListedItems)
            sb.AppendLine($"…and {items.Count - MaxListedItems} more");
    }

    private static string Plural(int n) => n == 1 ? "" : "s";

    private static string Need(int n) => n == 1 ? "needs" : "need";
}
