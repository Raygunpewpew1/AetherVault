using AetherVault.Models;

namespace AetherVault.Core;

/// <summary>Groups MTGJSON sample decks by product using catalog type, set code, and release date.</summary>
public static class MtgJsonDeckProductGrouping
{
    public static string ProductKey(MtgJsonDeckListEntry entry)
    {
        string type = Normalize(entry.Type);
        string code = Normalize(entry.Code);
        if (type.Length == 0 && code.Length == 0)
            return "other";
        if (type.Length == 0)
            return code;
        if (code.Length == 0)
            return type;
        return $"{type}|{code}";
    }

    public static string ProductTitle(MtgJsonDeckListEntry entry)
    {
        string type = Normalize(entry.Type);
        string code = Normalize(entry.Code);
        if (type.Length > 0 && code.Length > 0)
            return $"{type} · {code}";
        if (type.Length > 0)
            return type;
        if (code.Length > 0)
            return code;
        return "Other decks";
    }

    public static List<MtgJsonDeckProductGroup> Group(IEnumerable<MtgJsonDeckListEntry> decks)
    {
        return decks
            .GroupBy(ProductKey, StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                var items = g
                    .OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase)
                    .ToList();
                var sample = items[0];
                string release = NewestReleaseDate(items);
                string subtitle = string.IsNullOrEmpty(release)
                    ? $"{items.Count} deck{(items.Count == 1 ? "" : "s")}"
                    : $"{release} · {items.Count} deck{(items.Count == 1 ? "" : "s")}";
                return new MtgJsonDeckProductGroup(g.Key, ProductTitle(sample), subtitle, items);
            })
            .OrderByDescending(g => NewestReleaseDate(g), StringComparer.Ordinal)
            .ThenBy(g => g.Title, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static string NewestReleaseDate(IEnumerable<MtgJsonDeckListEntry> decks)
    {
        string newest = "";
        foreach (var deck in decks)
        {
            string date = Normalize(deck.ReleaseDate);
            if (date.Length > 0 && string.CompareOrdinal(date, newest) > 0)
                newest = date;
        }

        return newest;
    }

    private static string Normalize(string? value) => value?.Trim() ?? "";
}
