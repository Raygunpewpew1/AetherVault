using AetherVault.Core;
using AetherVault.Data;
using AetherVault.Services.DeckBuilder;
using CsvHelper;

namespace AetherVault.Services.ImportExport;

public sealed class DeckImportResult
{
    public int ImportedDecks { get; set; }
    public int ImportedCards { get; set; }

    /// <summary>Fatal or per-row failures (file unreadable, deck could not be created, card rejected by the deck).</summary>
    public List<string> Errors { get; set; } = [];

    public List<string> Warnings { get; set; } = [];

    /// <summary>Card names (or ids) that could not be matched to the local card database.</summary>
    public List<string> UnresolvedCards { get; set; } = [];

    /// <summary>Card lines intentionally left out (maybeboard / considering / tokens).</summary>
    public int SkippedCards { get; set; }

    /// <summary>Ids of decks created by this import, in creation order.</summary>
    public List<int> ImportedDeckIds { get; set; } = [];

    public bool HasProblems => Errors.Count > 0 || UnresolvedCards.Count > 0;
}

public class DeckImporter
{
    /// <summary>When import rows omit format, treat large lists as Commander (typical pasted EDH lists).</summary>
    private const int InferCommanderMinTotalCopies = 85;

    private const string DefaultDeckName = "Imported deck";

    private readonly DeckBuilderService _deckService;
    private readonly ICardRepository _cardRepo;

    public DeckImporter(DeckBuilderService deckService, ICardRepository cardRepo)
    {
        _deckService = deckService;
        _cardRepo = cardRepo;
    }

    // ── Public entry points ──────────────────────────────────────────

    /// <summary>
    /// Buffers the stream, detects CSV vs TXT when the file name has no extension (Android pickers),
    /// then imports as new deck(s).
    /// </summary>
    public async Task<DeckImportResult> ImportFromFileStreamAsync(
        Stream source,
        string? fileName,
        Action<string, int>? onProgress = null,
        CancellationToken cancellationToken = default)
    {
        var result = new DeckImportResult();
        var grouped = await ReadFileAsync(source, fileName, result, cancellationToken).ConfigureAwait(false);
        if (grouped == null)
            return result;

        await CreateDecksAsync(grouped, result, onProgress).ConfigureAwait(false);
        return result;
    }

    /// <summary>
    /// Reads a CSV/TXT deck file and adds every card to an existing deck (all decks in a multi-deck CSV are merged).
    /// The commander row is only applied when the deck has no commander yet.
    /// </summary>
    public async Task<DeckImportResult> ImportIntoDeckFromFileStreamAsync(
        int deckId,
        Stream source,
        string? fileName,
        Action<string, int>? onProgress = null,
        CancellationToken cancellationToken = default)
    {
        var result = new DeckImportResult();
        var deck = await _deckService.GetDeckAsync(deckId).ConfigureAwait(false);
        if (deck == null)
        {
            result.Errors.Add("Deck not found.");
            return result;
        }

        var grouped = await ReadFileAsync(source, fileName, result, cancellationToken).ConfigureAwait(false);
        if (grouped == null)
            return result;

        var rows = grouped.Values.SelectMany(static r => r).ToList();
        onProgress?.Invoke("Preparing card lookup index...", 0);
        var session = await new CardImportResolver(_cardRepo).CreateSessionAsync().ConfigureAwait(false);
        var knownUuids = await LoadKnownUuidsAsync(rows).ConfigureAwait(false);

        onProgress?.Invoke($"Adding cards to {deck.Name}...", 0);
        await AddRowsToDeckAsync(
            deckId, deck.Name, rows, session, knownUuids, result,
            allowSetCommander: string.IsNullOrWhiteSpace(deck.CommanderId)).ConfigureAwait(false);
        return result;
    }

    /// <summary>Imports a single deck from pre-built rows (e.g. URL download from Moxfield JSON).</summary>
    internal async Task<DeckImportResult> ImportPreparedDeckAsync(
        string deckName,
        string? formatText,
        IReadOnlyList<DeckCsvRowV1> rows,
        Action<string, int>? onProgress = null)
    {
        var result = new DeckImportResult();
        if (rows.Count == 0)
        {
            result.Errors.Add("No cards to import.");
            return result;
        }

        var baseName = string.IsNullOrWhiteSpace(deckName) ? DefaultDeckName : deckName.Trim();
        var list = new List<DeckCsvRowV1>(rows.Count);
        foreach (var r in rows)
        {
            list.Add(new DeckCsvRowV1
            {
                DeckName = baseName,
                Format = string.IsNullOrWhiteSpace(r.Format) ? formatText : r.Format,
                Section = r.Section,
                Quantity = r.Quantity,
                CardUuid = r.CardUuid,
                CardName = r.CardName,
                SetCode = r.SetCode,
                CollectorNumber = r.CollectorNumber,
                ScryfallId = r.ScryfallId,
            });
        }

        var grouped = new Dictionary<string, List<DeckCsvRowV1>>(StringComparer.OrdinalIgnoreCase)
        {
            [baseName] = list,
        };

        await CreateDecksAsync(grouped, result, onProgress).ConfigureAwait(false);
        return result;
    }

    public async Task<DeckImportResult> ImportFromPlainTextAsync(string text, string suggestedDeckName, Action<string, int>? onProgress = null)
    {
        var result = new DeckImportResult();
        var grouped = ReadTxt(text ?? "", suggestedDeckName, result);
        if (grouped == null)
            return result;

        await CreateDecksAsync(grouped, result, onProgress).ConfigureAwait(false);
        return result;
    }

    public async Task<DeckImportResult> ImportCsvAsync(Stream csvStream, Action<string, int>? onProgress = null, string? fallbackDeckName = null)
    {
        var result = new DeckImportResult();
        var grouped = await ReadCsvAsync(csvStream, fallbackDeckName, result, onProgress).ConfigureAwait(false);
        if (grouped == null)
            return result;

        await CreateDecksAsync(grouped, result, onProgress).ConfigureAwait(false);
        return result;
    }

    /// <summary>
    /// Imports a plain-text deck list (MTG Arena export, Moxfield TXT, etc.) as a single new deck.
    /// </summary>
    /// <param name="suggestedDeckName">Base name when the file has no <c>Name:</c> header (e.g. file name without extension).</param>
    public async Task<DeckImportResult> ImportTxtAsync(Stream txtStream, string suggestedDeckName, Action<string, int>? onProgress = null)
    {
        using var reader = new StreamReader(txtStream);
        var text = await reader.ReadToEndAsync().ConfigureAwait(false);
        return await ImportFromPlainTextAsync(text, suggestedDeckName, onProgress).ConfigureAwait(false);
    }

    // ── Reading ──────────────────────────────────────────────────────

    private async Task<Dictionary<string, List<DeckCsvRowV1>>?> ReadFileAsync(
        Stream source, string? fileName, DeckImportResult result, CancellationToken cancellationToken)
    {
        using var buffer = await DeckImportFormatSniffer.BufferEntireStreamAsync(source, cancellationToken).ConfigureAwait(false);
        var kind = DeckImportFormatSniffer.DetectFormat(fileName, buffer);
        var suggestedName = Path.GetFileNameWithoutExtension(fileName ?? "");
        if (string.IsNullOrWhiteSpace(suggestedName))
            suggestedName = DefaultDeckName;
        buffer.Position = 0;

        if (kind == DeckImportFormatSniffer.DeckImportKind.Csv)
            return await ReadCsvAsync(buffer, suggestedName, result, onProgress: null).ConfigureAwait(false);

        using var reader = new StreamReader(buffer);
        var text = await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
        return ReadTxt(text, suggestedName, result);
    }

    /// <summary>
    /// Reads AetherVault deck CSV (multi-deck, "Deck Name" column) or third-party single-deck CSV
    /// (Archidekt / Moxfield / ManaBox style: Quantity + Name, optional Board/Categories).
    /// </summary>
    private static async Task<Dictionary<string, List<DeckCsvRowV1>>?> ReadCsvAsync(
        Stream csvStream, string? fallbackDeckName, DeckImportResult result, Action<string, int>? onProgress)
    {
        using var reader = new StreamReader(csvStream);
        using var csv = new CsvReader(reader, CsvImportHelpers.CreateReaderConfiguration());

        if (!await csv.ReadAsync().ConfigureAwait(false) || !csv.ReadHeader() || csv.HeaderRecord is not { Length: > 0 } headers)
        {
            result.Errors.Add("Empty file or missing header");
            return null;
        }

        var lowerHeaders = CsvImportHelpers.ToLowerHeaders(headers);

        int deckNameIdx = CsvImportHelpers.FindHeader(lowerHeaders, "deck name", "deck");
        int formatIdx = CsvImportHelpers.FindHeader(lowerHeaders, "format");
        int sectionIdx = CsvImportHelpers.FindHeader(lowerHeaders, "section", "board", "categories", "category");
        int qtyIdx = CsvImportHelpers.FindHeader(lowerHeaders, "quantity", "qty", "count", "amount");
        int uuidIdx = CsvImportHelpers.FindHeader(lowerHeaders, "card uuid", "uuid", "cardid", "card id");
        int cardNameIdx = CsvImportHelpers.FindHeader(lowerHeaders, "card name", "name", "card");
        int setIdx = CsvImportHelpers.FindHeader(lowerHeaders, "set code", "edition code", "set", "edition", "edition name", "set name");
        int numberIdx = CsvImportHelpers.FindHeader(lowerHeaders, "collector number", "number", "card number", "collector #");
        int scryfallIdx = CsvImportHelpers.FindHeader(lowerHeaders, "scryfall id", "scryfall_id");

        if (uuidIdx == -1 && cardNameIdx == -1 && scryfallIdx == -1)
        {
            result.Errors.Add("Could not find a card column. The CSV needs a 'Name' (or 'Card Name', 'Scryfall ID', 'Card UUID') column.");
            return null;
        }

        var singleDeckName = string.IsNullOrWhiteSpace(fallbackDeckName) ? DefaultDeckName : fallbackDeckName.Trim();
        var grouped = new Dictionary<string, List<DeckCsvRowV1>>(StringComparer.OrdinalIgnoreCase);

        while (await csv.ReadAsync().ConfigureAwait(false))
        {
            int row = csv.Parser.Row;

            var deckName = deckNameIdx != -1 ? (csv.GetField(deckNameIdx)?.Trim() ?? "") : singleDeckName;
            if (string.IsNullOrWhiteSpace(deckName))
                continue;

            var cardName = cardNameIdx != -1 ? csv.GetField(cardNameIdx)?.Trim() : null;
            var cardUuid = uuidIdx != -1 ? csv.GetField(uuidIdx)?.Trim() : null;
            var scryfallId = scryfallIdx != -1 ? csv.GetField(scryfallIdx)?.Trim() : null;
            if (string.IsNullOrWhiteSpace(cardName) && string.IsNullOrWhiteSpace(cardUuid) && string.IsNullOrWhiteSpace(scryfallId))
                continue;

            var section = DeckCsvV1.Sections.Classify(sectionIdx != -1 ? csv.GetField(sectionIdx) : null);
            if (section == null)
            {
                result.SkippedCards++;
                continue;
            }

            if (!CsvImportHelpers.TryParseQuantity(qtyIdx != -1 ? csv.GetField(qtyIdx) : null, out int qty))
            {
                result.Errors.Add($"Row {row}: quantity '{csv.GetField(qtyIdx)}' is not a number ({cardName ?? cardUuid}).");
                continue;
            }

            if (qty <= 0)
                continue;

            if (!grouped.TryGetValue(deckName, out var list))
            {
                list = [];
                grouped[deckName] = list;
            }

            list.Add(new DeckCsvRowV1
            {
                DeckName = deckName,
                Format = formatIdx != -1 ? csv.GetField(formatIdx)?.Trim() : null,
                Section = section,
                Quantity = qty,
                CardUuid = cardUuid,
                CardName = cardName,
                SetCode = setIdx != -1 ? csv.GetField(setIdx)?.Trim() : null,
                CollectorNumber = numberIdx != -1 ? csv.GetField(numberIdx)?.Trim() : null,
                ScryfallId = scryfallId,
            });

            if (row % 250 == 0)
                onProgress?.Invoke($"Reading CSV... ({row} rows)", row);
        }

        if (grouped.Count == 0)
        {
            result.Errors.Add("No card rows found in file.");
            return null;
        }

        return grouped;
    }

    private static Dictionary<string, List<DeckCsvRowV1>>? ReadTxt(string text, string suggestedDeckName, DeckImportResult result)
    {
        var lines = DeckTxtFormat.Parse(text, out var metaName, out int skipped);
        result.SkippedCards += skipped;
        if (lines.Count == 0)
        {
            result.Errors.Add("No card lines found. Each line should look like \"1 Sol Ring\" or \"4 Opt (XLN) 65\".");
            return null;
        }

        var baseName = !string.IsNullOrWhiteSpace(metaName) ? metaName.Trim() : (suggestedDeckName ?? "").Trim();
        if (baseName.Length == 0)
            baseName = DefaultDeckName;

        string? formatHint = lines.Any(static l => l.Section == DeckCsvV1.Sections.Commander)
            ? DeckFormat.Commander.ToDbField()
            : null;

        var rows = new List<DeckCsvRowV1>(lines.Count);
        foreach (var line in lines)
        {
            rows.Add(new DeckCsvRowV1
            {
                DeckName = baseName,
                Format = formatHint,
                Section = line.Section,
                Quantity = line.Quantity,
                CardName = line.CardName,
                SetCode = line.SetCode,
                CollectorNumber = line.CollectorNumber,
            });
        }

        return new Dictionary<string, List<DeckCsvRowV1>>(StringComparer.OrdinalIgnoreCase) { [baseName] = rows };
    }

    // ── Writing ──────────────────────────────────────────────────────

    private async Task CreateDecksAsync(
        Dictionary<string, List<DeckCsvRowV1>> grouped,
        DeckImportResult result,
        Action<string, int>? onProgress)
    {
        onProgress?.Invoke("Preparing card lookup index...", 0);
        var session = await new CardImportResolver(_cardRepo).CreateSessionAsync().ConfigureAwait(false);
        var knownUuids = await LoadKnownUuidsAsync(grouped.Values.SelectMany(static r => r)).ConfigureAwait(false);

        var existingNames = new HashSet<string>(
            (await _deckService.GetDecksAsync().ConfigureAwait(false)).Select(d => d.Name),
            StringComparer.OrdinalIgnoreCase);

        int deckIndex = 0;
        foreach (var (sourceDeckName, rows) in grouped)
        {
            deckIndex++;
            if (rows.Count == 0) continue;

            var format = InferFormat(rows);
            string deckName = MakeUniqueName(sourceDeckName, existingNames);
            existingNames.Add(deckName);

            onProgress?.Invoke($"Importing deck {deckIndex}/{grouped.Count}: {deckName}", deckIndex);

            int deckId;
            try
            {
                deckId = await _deckService.CreateDeckAsync(deckName, format, description: "").ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                result.Errors.Add($"Deck '{sourceDeckName}': could not create deck: {ex.Message}");
                continue;
            }

            result.ImportedDecks++;
            result.ImportedDeckIds.Add(deckId);
            await AddRowsToDeckAsync(deckId, deckName, rows, session, knownUuids, result, allowSetCommander: true).ConfigureAwait(false);
        }
    }

    private static DeckFormat InferFormat(List<DeckCsvRowV1> rows)
    {
        var formatText = rows.Select(r => r.Format).FirstOrDefault(f => !string.IsNullOrWhiteSpace(f))?.Trim();
        var format = EnumExtensions.ParseDeckFormat(formatText);
        if (!string.IsNullOrWhiteSpace(formatText) || format != DeckFormat.Standard)
            return format;

        // Plain-text pastes often lack a Commander section; default Standard then rejects EDH cards.
        // 60+15 is max for tournament 60-card formats — above that, assume Commander.
        if (rows.Any(static r => r.Section == DeckCsvV1.Sections.Commander))
            return DeckFormat.Commander;

        int totalCopies = 0;
        foreach (var r in rows)
            totalCopies += Math.Max(0, r.Quantity);
        return totalCopies >= InferCommanderMinTotalCopies ? DeckFormat.Commander : format;
    }

    /// <summary>Card UUIDs from the file that still exist in the local DB (exports from an older DB may carry stale ids).</summary>
    private async Task<HashSet<string>> LoadKnownUuidsAsync(IEnumerable<DeckCsvRowV1> rows)
    {
        var uuids = rows
            .Select(static r => r.CardUuid?.Trim())
            .Where(static u => !string.IsNullOrEmpty(u))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (uuids.Length == 0)
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var cards = await _cardRepo.GetCardsAsync(uuids!).ConfigureAwait(false);
        return new HashSet<string>(cards.Keys, StringComparer.OrdinalIgnoreCase);
    }

    private async Task AddRowsToDeckAsync(
        int deckId,
        string deckName,
        List<DeckCsvRowV1> rows,
        CardImportResolver.Session resolveSession,
        HashSet<string> knownUuids,
        DeckImportResult result,
        bool allowSetCommander)
    {
        // Keep the first successful commander; later commander rows (partners) go in the Commander section.
        bool commanderSet = !allowSetCommander;

        foreach (var r in rows)
        {
            string section = DeckCsvV1.Sections.Normalize(r.Section);

            string? uuid = r.CardUuid?.Trim();
            if (string.IsNullOrEmpty(uuid) || !knownUuids.Contains(uuid))
            {
                uuid = resolveSession.ResolveFromLookup(r.ScryfallId, r.SetCode, r.CollectorNumber, r.CardName);
                if (string.IsNullOrWhiteSpace(uuid))
                    uuid = await resolveSession.ResolveFromFallbackAsync(r.ScryfallId, r.SetCode, r.CollectorNumber, r.CardName).ConfigureAwait(false);
            }

            if (string.IsNullOrWhiteSpace(uuid))
            {
                var display = !string.IsNullOrWhiteSpace(r.CardName) ? r.CardName : (r.ScryfallId ?? r.CardUuid ?? "(unknown)");
                result.UnresolvedCards.Add(r.Quantity > 1 ? $"{r.Quantity}× {display}" : display);
                continue;
            }

            if (section == DeckCsvV1.Sections.Commander && !commanderSet)
            {
                if (r.Quantity != 1)
                    result.Warnings.Add($"Deck '{deckName}': commander row quantity was {r.Quantity}; using 1.");

                var setCmd = await _deckService.SetCommanderAsync(deckId, uuid).ConfigureAwait(false);
                if (setCmd.IsError)
                {
                    // Fall back to importing it as a commander-section card entry (so it isn't lost).
                    result.Warnings.Add($"Deck '{deckName}': could not set commander ({setCmd.Message}); importing as Commander section card instead.");
                    var add = await _deckService.AddCardAsync(deckId, uuid, 1, DeckCsvV1.Sections.Commander, skipLegalityCheck: true).ConfigureAwait(false);
                    if (!add.IsSuccess)
                    {
                        result.Errors.Add($"Deck '{deckName}': could not add commander card: {add.Message}");
                        continue;
                    }
                }
                else if (setCmd.IsWarning && !string.IsNullOrWhiteSpace(setCmd.Message))
                {
                    result.Warnings.Add($"Deck '{deckName}': {setCmd.Message}");
                }

                commanderSet = true;
                result.ImportedCards += 1;
                continue;
            }

            // Trust import source (same as MTGJSON import); DB legality gaps should not block deck lists.
            var addResult = await _deckService.AddCardAsync(deckId, uuid, r.Quantity, section, skipLegalityCheck: true).ConfigureAwait(false);
            if (addResult.IsError)
            {
                var display = !string.IsNullOrWhiteSpace(r.CardName) ? r.CardName : uuid;
                result.Errors.Add($"Could not add {r.Quantity}× {display} to {section}: {addResult.Message}");
                continue;
            }

            result.ImportedCards += r.Quantity;
        }
    }

    private static string MakeUniqueName(string baseName, HashSet<string> usedNames)
    {
        var name = baseName.Trim();
        if (name.Length == 0) name = DefaultDeckName;

        if (!usedNames.Contains(name)) return name;

        for (int i = 2; i < 1000; i++)
        {
            var candidate = $"{name} (import {i})";
            if (!usedNames.Contains(candidate)) return candidate;
        }

        return $"{name} (import {DateTime.Now:yyyyMMddHHmmss})";
    }
}
