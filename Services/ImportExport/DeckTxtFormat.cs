using System.Text.RegularExpressions;

namespace AetherVault.Services.ImportExport;

/// <summary>
/// Parses common plain-text deck lists (MTG Arena exports, Moxfield TXT, Cockatrice-style lines).
/// </summary>
public static class DeckTxtFormat
{
    private static readonly Regex QuantityPrefix = new(
        @"^\s*(\d+)\s*[xX]?\s+",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex ArenaTailParen = new(
        @"\s+\(([A-Za-z0-9]{1,8})\)\s+(\S+)\s*$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex ArenaTailBracket = new(
        @"\s+\[([A-Za-z0-9]{1,8})\]\s+(\S+)\s*$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    // Bracketed upper-case set codes ("[C21]") are not categories.
    private static readonly Regex TrailingDecoration = new(
        @"\s*(?:\*(?<star>[A-Za-z]+)\*|\^[^\^]*\^|\[(?![A-Z0-9]{2,6}\])(?<cat>[^\]]*)\])\s*$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>
    /// One parsed card line (section is normalized to Main / Sideboard / Commander).
    /// </summary>
    public sealed record Line(int Quantity, string CardName, string? SetCode, string? CollectorNumber, string Section);

    /// <summary>
    /// Parses deck text into card lines. Empty lines and # comments are skipped.
    /// </summary>
    /// <param name="text">Full file contents.</param>
    /// <param name="deckNameFromMetadata">If the file contains a leading <c>Name: ...</c> line, this receives that value.</param>
    public static IReadOnlyList<Line> Parse(string text, out string? deckNameFromMetadata) =>
        Parse(text, out deckNameFromMetadata, out _);

    /// <param name="skippedLines">Card lines intentionally dropped (maybeboard / considering categories).</param>
    public static IReadOnlyList<Line> Parse(string text, out string? deckNameFromMetadata, out int skippedLines)
    {
        deckNameFromMetadata = null;
        skippedLines = 0;
        var rows = new List<Line>();
        var blocks = new List<int>();
        var section = DeckCsvV1.Sections.Main;
        var skipSection = false;
        var seenFirstCardOrSection = false;
        var inAboutBlock = false;
        var sawExplicitSection = false;
        int block = 0;
        bool blockHasCards = false;

        using var reader = new StringReader(text ?? "");
        string? raw;
        while ((raw = reader.ReadLine()) != null)
        {
            var line = raw.Trim();
            if (line.Length == 0)
            {
                if (blockHasCards)
                {
                    block++;
                    blockHasCards = false;
                }
                continue;
            }

            if (line.StartsWith("#", StringComparison.Ordinal) || line.StartsWith("//", StringComparison.Ordinal))
                continue;

            // MTG Arena export: "About" block followed by "Name <deck name>".
            if (!seenFirstCardOrSection && line.Equals("About", StringComparison.OrdinalIgnoreCase))
            {
                inAboutBlock = true;
                continue;
            }

            if (!seenFirstCardOrSection &&
                line.StartsWith("Name:", StringComparison.OrdinalIgnoreCase))
            {
                deckNameFromMetadata = line["Name:".Length..].Trim();
                if (deckNameFromMetadata.Length == 0)
                    deckNameFromMetadata = null;
                continue;
            }

            if (inAboutBlock && line.StartsWith("Name ", StringComparison.OrdinalIgnoreCase))
            {
                deckNameFromMetadata = line["Name ".Length..].Trim();
                if (deckNameFromMetadata.Length == 0)
                    deckNameFromMetadata = null;
                continue;
            }

            if (TryParseSectionHeader(line, out var newSection, out var isSkipped))
            {
                seenFirstCardOrSection = true;
                inAboutBlock = false;
                sawExplicitSection = true;
                skipSection = isSkipped;
                section = newSection;
                continue;
            }

            if (skipSection)
            {
                if (LooksLikeCardLine(line))
                    skippedLines++;
                continue;
            }

            seenFirstCardOrSection = true;
            inAboutBlock = false;

            var parsed = ParseCardLine(line, section, out var explicitSection, out var skipped);
            if (skipped)
            {
                skippedLines++;
                continue;
            }

            if (parsed != null)
            {
                sawExplicitSection |= explicitSection;
                rows.Add(parsed);
                blocks.Add(block);
                blockHasCards = true;
            }
        }

        if (!sawExplicitSection)
            ApplyBlankLineSections(rows, blocks);

        return rows;
    }

    private static bool LooksLikeCardLine(string line) => QuantityPrefix.IsMatch(line);

    /// <summary>
    /// Header-less lists (MTGO / Arena / Moxfield plain text) separate the sideboard or commander with a blank line.
    /// 60-card style: small trailing block → Sideboard. 100-card style: a 1–2 card block at either end → Commander.
    /// </summary>
    private static void ApplyBlankLineSections(List<Line> rows, List<int> blocks)
    {
        if (rows.Count == 0) return;
        int firstBlock = blocks[0];
        int lastBlock = blocks[^1];
        if (firstBlock == lastBlock) return;

        int total = 0, firstQty = 0, lastQty = 0, firstCount = 0, lastCount = 0;
        for (int i = 0; i < rows.Count; i++)
        {
            total += rows[i].Quantity;
            if (blocks[i] == firstBlock) { firstQty += rows[i].Quantity; firstCount++; }
            if (blocks[i] == lastBlock) { lastQty += rows[i].Quantity; lastCount++; }
        }

        bool commanderSized = total >= 95;
        if (commanderSized && lastCount <= 2 && lastQty <= 2)
        {
            Reassign(lastBlock, DeckCsvV1.Sections.Commander);
            return;
        }

        if (commanderSized && firstCount <= 2 && firstQty <= 2)
        {
            Reassign(firstBlock, DeckCsvV1.Sections.Commander);
            return;
        }

        if (!commanderSized && lastQty <= 15 && total - lastQty >= 40)
            Reassign(lastBlock, DeckCsvV1.Sections.Sideboard);

        void Reassign(int targetBlock, string newSection)
        {
            for (int i = 0; i < rows.Count; i++)
            {
                if (blocks[i] == targetBlock)
                    rows[i] = rows[i] with { Section = newSection };
            }
        }
    }

    private static bool TryParseSectionHeader(string line, out string normalizedSection, out bool isTokensSection)
    {
        normalizedSection = DeckCsvV1.Sections.Main;
        isTokensSection = false;

        var key = line.TrimEnd(':').Trim();
        if (key.Length == 0)
            return false;

        // ManaBox / some exporters: [COMMANDER], [CREATURES], [LANDS], …
        if (key.Length >= 2 && key[0] == '[' && key[^1] == ']')
            key = key[1..^1].Trim();

        if (key.Length == 0)
            return false;

        if (key.Equals("Main", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("Maindeck", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("Main deck", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("MD", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("Deck", StringComparison.OrdinalIgnoreCase))
        {
            normalizedSection = DeckCsvV1.Sections.Main;
            return true;
        }

        if (key.Equals("Sideboard", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("SB", StringComparison.OrdinalIgnoreCase))
        {
            normalizedSection = DeckCsvV1.Sections.Sideboard;
            return true;
        }

        if (key.Equals("Commander", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("Commanders", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("CMD", StringComparison.OrdinalIgnoreCase))
        {
            normalizedSection = DeckCsvV1.Sections.Commander;
            return true;
        }

        if (key.Equals("Companion", StringComparison.OrdinalIgnoreCase))
        {
            normalizedSection = DeckCsvV1.Sections.Sideboard;
            return true;
        }

        if (key.Equals("Maybeboard", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("Maybe", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("Considering", StringComparison.OrdinalIgnoreCase))
        {
            isTokensSection = true;
            return true;
        }

        if (key.Equals("Tokens", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("Token", StringComparison.OrdinalIgnoreCase))
        {
            isTokensSection = true;
            return true;
        }

        // Typal groupings (ManaBox text export, etc.) — all mainboard in our deck model
        if (key.Equals("Planeswalkers", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("Creatures", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("Artifact", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("Artifacts", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("Instant", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("Instants", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("Sorcery", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("Sorceries", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("Enchantment", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("Enchantments", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("Land", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("Lands", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("Battles", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("Battle", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("Dungeon", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("Dungeons", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("Planeswalker", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("Creature", StringComparison.OrdinalIgnoreCase))
        {
            normalizedSection = DeckCsvV1.Sections.Main;
            return true;
        }

        return false;
    }

    internal static Line? ParseCardLine(string line, string defaultSection) =>
        ParseCardLine(line, defaultSection, out _, out _);

    /// <param name="explicitSection">True when the line itself names its section (SB:, CMDR:, Archidekt category).</param>
    /// <param name="skipped">True when the line belongs to a board we don't import (maybeboard category).</param>
    internal static Line? ParseCardLine(string line, string defaultSection, out bool explicitSection, out bool skipped)
    {
        explicitSection = false;
        skipped = false;
        line = line.Trim();
        if (line.Length == 0)
            return null;

        var section = defaultSection;

        if (line.StartsWith("SB:", StringComparison.OrdinalIgnoreCase))
        {
            section = DeckCsvV1.Sections.Sideboard;
            explicitSection = true;
            line = line["SB:".Length..].Trim();
        }
        else if (line.StartsWith("SIDEBOARD:", StringComparison.OrdinalIgnoreCase))
        {
            section = DeckCsvV1.Sections.Sideboard;
            explicitSection = true;
            line = line["SIDEBOARD:".Length..].Trim();
        }
        else if (line.StartsWith("CMDR:", StringComparison.OrdinalIgnoreCase) ||
                 line.StartsWith("COMMANDER:", StringComparison.OrdinalIgnoreCase))
        {
            section = DeckCsvV1.Sections.Commander;
            explicitSection = true;
            var cut = line.StartsWith("CMDR:", StringComparison.OrdinalIgnoreCase) ? "CMDR:".Length : "COMMANDER:".Length;
            line = line[cut..].Trim();
        }

        // MTGO-style foil marker
        if (line.StartsWith("*F*", StringComparison.OrdinalIgnoreCase))
            line = line[3..].Trim();

        // Trailing decorations: Moxfield "*F*"/"*E*", Archidekt "^Have,#37d67a^" tags and "[Ramp]" / "[Commander{top}]" categories.
        while (true)
        {
            var tagMatch = TrailingDecoration.Match(line);
            if (!tagMatch.Success)
                break;

            if (tagMatch.Groups["star"].Value.Equals("CMDR", StringComparison.OrdinalIgnoreCase))
            {
                section = DeckCsvV1.Sections.Commander;
                explicitSection = true;
            }

            var category = tagMatch.Groups["cat"];
            if (category.Success)
            {
                var classified = DeckCsvV1.Sections.Classify(category.Value);
                if (classified == null)
                {
                    skipped = true;
                    return null;
                }

                if (classified != DeckCsvV1.Sections.Main)
                {
                    section = classified;
                    explicitSection = true;
                }
            }

            line = line[..tagMatch.Index].TrimEnd();
        }

        var qtyMatch = QuantityPrefix.Match(line);
        int quantity = 1;
        if (qtyMatch.Success)
        {
            int.TryParse(qtyMatch.Groups[1].Value, out quantity);
            line = line[qtyMatch.Length..].Trim();
        }

        if (quantity <= 0 || line.Length == 0)
            return null;

        string? setCode = null;
        string? collectorNumber = null;

        var tailMatch = ArenaTailParen.Match(line);
        if (!tailMatch.Success)
            tailMatch = ArenaTailBracket.Match(line);

        if (tailMatch.Success)
        {
            var namePart = line[..tailMatch.Index].Trim();
            if (namePart.Length > 0)
            {
                setCode = tailMatch.Groups[1].Value;
                collectorNumber = tailMatch.Groups[2].Value;
                line = namePart;
            }
        }

        section = DeckCsvV1.Sections.Normalize(section);
        return new Line(quantity, line, setCode, collectorNumber, section);
    }
}
