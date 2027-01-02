using AetherVault.Core;

namespace AetherVault.Services;

/// <summary>
/// Parse, serialize, and order the formats shown on card-detail legalities.
/// Empty stored value means every format (the default).
/// </summary>
public static class LegalityFormatSelection
{
    public static readonly DeckFormat[] AllFormats = Enum.GetValues<DeckFormat>();

    /// <summary>Formats most people actually play. Used as a one-tap starting set.</summary>
    public static readonly DeckFormat[] PopularFormats =
    [
        DeckFormat.Standard,
        DeckFormat.Pioneer,
        DeckFormat.Modern,
        DeckFormat.Commander,
        DeckFormat.Brawl
    ];

    public static bool ShowsAll(IReadOnlyCollection<DeckFormat> formats)
    {
        if (formats.Count != AllFormats.Length)
            return false;

        var set = formats as HashSet<DeckFormat> ?? [.. formats];
        foreach (var format in AllFormats)
        {
            if (!set.Contains(format))
                return false;
        }

        return true;
    }

    public static DeckFormat[] Order(IEnumerable<DeckFormat> formats)
    {
        var set = formats as HashSet<DeckFormat> ?? [.. formats];
        if (set.Count == 0)
            return [];

        return [.. AllFormats.Where(set.Contains)];
    }

    /// <summary>Empty string means all formats, so first-run users keep the full list.</summary>
    public static string Serialize(IEnumerable<DeckFormat> formats)
    {
        var ordered = Order(formats);
        if (ordered.Length == 0 || ShowsAll(ordered))
            return "";

        return string.Join(',', ordered.Select(static format => format.ToString()));
    }

    public static DeckFormat[] Parse(string? stored)
    {
        if (string.IsNullOrWhiteSpace(stored)
            || stored.Equals("all", StringComparison.OrdinalIgnoreCase))
            return AllFormats;

        var set = new HashSet<DeckFormat>();
        foreach (var part in stored.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (Enum.TryParse(part, ignoreCase: true, out DeckFormat format))
                set.Add(format);
        }

        return set.Count == 0 ? AllFormats : Order(set);
    }

    public static string ButtonLabel(IReadOnlyList<DeckFormat> formats) =>
        ShowsAll(formats) ? "All formats" : $"{formats.Count} formats";
}
