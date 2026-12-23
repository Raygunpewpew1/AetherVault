using AetherVault.Data;
using AetherVault.Models;

namespace AetherVault.Services.ImportExport;

internal sealed class CardImportResolver(ICardRepository cardRepo)
{
    private readonly ICardRepository _cardRepo = cardRepo;

    internal async Task<Session> CreateSessionAsync()
    {
        var lookupRows = await _cardRepo.GetImportLookupRowsAsync();
        var index = BuildLookupIndex(lookupRows);
        return new Session(_cardRepo, index);
    }

    internal sealed class Session
    {
        private readonly ICardRepository _cardRepo;
        private readonly ImportLookupIndex _index;

        // Fallback caches store both hits and misses (null) to avoid repeated misses.
        private readonly Dictionary<string, string?> _scryfallFallbackCache = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string?> _setNumberFallbackCache = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string?> _nameSetFallbackCache = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string?> _nameExactFallbackCache = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string?> _namePartialFallbackCache = new(StringComparer.OrdinalIgnoreCase);

        internal Session(ICardRepository cardRepo, ImportLookupIndex index)
        {
            _cardRepo = cardRepo;
            _index = index;
        }

        internal string? ResolveFromLookup(string? scryfallId, string? set, string? number, string? name)
        {
            if (!string.IsNullOrWhiteSpace(scryfallId) &&
                _index.ByScryfallId.TryGetValue(NormalizeKey(scryfallId), out var scryfallUuid))
            {
                return scryfallUuid;
            }

            var setNumberKey = BuildSetNumberKey(set, number);
            if (!string.IsNullOrEmpty(setNumberKey) &&
                _index.BySetNumber.TryGetValue(setNumberKey, out var setNumberUuid))
            {
                return setNumberUuid;
            }

            var normalizedName = NormalizeKey(name);
            if (string.IsNullOrEmpty(normalizedName))
                return null;

            if (!_index.ByName.TryGetValue(normalizedName, out var candidates) || candidates.Count == 0)
            {
                var splitName = NormalizeSplitCardName(normalizedName);
                if (splitName == null ||
                    !_index.ByName.TryGetValue(splitName, out candidates) ||
                    candidates.Count == 0)
                {
                    return null;
                }
            }

            var normalizedSet = NormalizeKey(set);
            if (!string.IsNullOrEmpty(normalizedSet))
            {
                for (int i = 0; i < candidates.Count; i++)
                {
                    var candidate = candidates[i];
                    if (string.Equals(NormalizeKey(candidate.SetCode), normalizedSet, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(NormalizeKey(candidate.SetName), normalizedSet, StringComparison.OrdinalIgnoreCase))
                    {
                        return candidate.Uuid;
                    }
                }
            }

            return candidates[0].Uuid;
        }

        internal async Task<string?> ResolveFromFallbackAsync(string? scryfallId, string? set, string? number, string? name)
        {
            if (!string.IsNullOrWhiteSpace(scryfallId))
            {
                var cacheKey = NormalizeKey(scryfallId);
                if (!_scryfallFallbackCache.TryGetValue(cacheKey, out var cachedUuid))
                {
                    var helper = _cardRepo.CreateSearchHelper();
                    helper.SearchCards(includeTokens: true).WhereScryfallId(cacheKey).Limit(1);
                    var matches = await _cardRepo.SearchAdvancedAsync(helper);
                    cachedUuid = matches.Length > 0 ? matches[0].Uuid : null;
                    _scryfallFallbackCache[cacheKey] = cachedUuid;
                }

                if (!string.IsNullOrEmpty(cachedUuid))
                {
                    return cachedUuid;
                }
            }

            var setNumberKey = BuildSetNumberKey(set, number);
            if (!string.IsNullOrEmpty(setNumberKey))
            {
                if (!_setNumberFallbackCache.TryGetValue(setNumberKey, out var cachedUuid))
                {
                    var helper = _cardRepo.CreateSearchHelper();
                    helper.SearchCards(includeTokens: true).WhereSet(set!).WhereNumber(number!).Limit(1);
                    var matches = await _cardRepo.SearchAdvancedAsync(helper);
                    cachedUuid = matches.Length > 0 ? matches[0].Uuid : null;
                    _setNumberFallbackCache[setNumberKey] = cachedUuid;
                }

                if (!string.IsNullOrEmpty(cachedUuid))
                {
                    return cachedUuid;
                }
            }

            var normalizedName = NormalizeKey(name);
            if (!string.IsNullOrEmpty(normalizedName) && !string.IsNullOrWhiteSpace(set))
            {
                var nameSetKey = $"{normalizedName}|{NormalizeKey(set)}";
                if (!_nameSetFallbackCache.TryGetValue(nameSetKey, out var cachedUuid))
                {
                    var helper = _cardRepo.CreateSearchHelper();
                    helper.SearchCards(includeTokens: true).WhereNameEquals(name!).WherePrimarySideOnly().Limit(100);
                    var matches = await _cardRepo.SearchAdvancedAsync(helper);

                    Card? chosen = null;
                    for (int i = 0; i < matches.Length; i++)
                    {
                        var card = matches[i];
                        if (card.SetCode.Equals(set, StringComparison.OrdinalIgnoreCase) ||
                            (!string.IsNullOrWhiteSpace(card.SetName) && card.SetName.Equals(set, StringComparison.OrdinalIgnoreCase)))
                        {
                            chosen = card;
                            break;
                        }
                    }

                    chosen ??= matches.FirstOrDefault();
                    cachedUuid = chosen?.Uuid;
                    _nameSetFallbackCache[nameSetKey] = cachedUuid;
                }

                if (!string.IsNullOrEmpty(cachedUuid))
                {
                    return cachedUuid;
                }
            }

            if (!string.IsNullOrEmpty(normalizedName))
            {
                if (!_nameExactFallbackCache.TryGetValue(normalizedName, out var cachedUuid))
                {
                    var helper = _cardRepo.CreateSearchHelper();
                    helper.SearchCards(includeTokens: true).WhereNameEquals(name!).WherePrimarySideOnly().Limit(1);
                    var matches = await _cardRepo.SearchAdvancedAsync(helper);
                    cachedUuid = matches.Length > 0 ? matches[0].Uuid : null;
                    _nameExactFallbackCache[normalizedName] = cachedUuid;
                }

                if (!string.IsNullOrEmpty(cachedUuid))
                {
                    return cachedUuid;
                }

                if (!_namePartialFallbackCache.TryGetValue(normalizedName, out cachedUuid))
                {
                    var helper = _cardRepo.CreateSearchHelper();
                    helper.SearchCards(includeTokens: true).WhereNameContains(name!).WherePrimarySideOnly().Limit(50);
                    var candidates = await _cardRepo.SearchAdvancedAsync(helper);

                    Card? chosen = null;
                    for (int i = 0; i < candidates.Length; i++)
                    {
                        if (candidates[i].Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                        {
                            chosen = candidates[i];
                            break;
                        }
                    }

                    chosen ??= candidates.FirstOrDefault();
                    cachedUuid = chosen?.Uuid;
                    _namePartialFallbackCache[normalizedName] = cachedUuid;
                }

                if (!string.IsNullOrEmpty(cachedUuid))
                {
                    return cachedUuid;
                }
            }

            return null;
        }
    }

    internal sealed record ImportCandidate(string Uuid, string SetCode, string? SetName, int PrintingRank, string ReleaseDate);

    internal sealed class ImportLookupIndex
    {
        public Dictionary<string, string> ByScryfallId { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, string> BySetNumber { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, List<ImportCandidate>> ByName { get; } = new(StringComparer.OrdinalIgnoreCase);
    }

    private static ImportLookupIndex BuildLookupIndex(IReadOnlyList<ImportLookupRow> rows)
    {
        var index = new ImportLookupIndex();

        foreach (var row in rows)
        {
            if (string.IsNullOrWhiteSpace(row.Uuid))
            {
                continue;
            }

            if (!string.IsNullOrWhiteSpace(row.ScryfallId))
            {
                index.ByScryfallId.TryAdd(NormalizeKey(row.ScryfallId), row.Uuid);
            }

            if (!string.IsNullOrWhiteSpace(row.Number))
            {
                var setCodeKey = BuildSetNumberKey(row.SetCode, row.Number);
                if (!string.IsNullOrEmpty(setCodeKey))
                {
                    index.BySetNumber.TryAdd(setCodeKey, row.Uuid);
                }

                var setNameKey = BuildSetNumberKey(row.SetName, row.Number);
                if (!string.IsNullOrEmpty(setNameKey))
                {
                    index.BySetNumber.TryAdd(setNameKey, row.Uuid);
                }
            }

            var candidate = new ImportCandidate(row.Uuid, row.SetCode, row.SetName, row.PrintingRank, row.ReleaseDate ?? "");
            var name = NormalizeKey(row.Name);
            var faceName = NormalizeKey(row.FaceName);
            var asciiName = NormalizeKey(row.AsciiName);
            AddNameCandidate(index.ByName, name, candidate);
            if (!faceName.Equals(name, StringComparison.OrdinalIgnoreCase))
                AddNameCandidate(index.ByName, faceName, candidate);
            if (!asciiName.Equals(name, StringComparison.OrdinalIgnoreCase) &&
                !asciiName.Equals(faceName, StringComparison.OrdinalIgnoreCase))
                AddNameCandidate(index.ByName, asciiName, candidate);
        }

        // Name-only matches take candidates[0]: prefer regular paper printings, newest first.
        foreach (var list in index.ByName.Values)
        {
            if (list.Count > 1)
                list.Sort(CompareCandidates);
        }

        return index;
    }

    private static int CompareCandidates(ImportCandidate a, ImportCandidate b)
    {
        int byRank = a.PrintingRank.CompareTo(b.PrintingRank);
        if (byRank != 0) return byRank;
        return string.CompareOrdinal(b.ReleaseDate, a.ReleaseDate);
    }

    private static void AddNameCandidate(
        Dictionary<string, List<ImportCandidate>> byName,
        string normalized,
        ImportCandidate candidate)
    {
        if (string.IsNullOrEmpty(normalized))
            return;

        if (!byName.TryGetValue(normalized, out var candidates))
        {
            byName[normalized] = [candidate];
            return;
        }

        candidates.Add(candidate);
    }

    private static string NormalizeKey(string? value) =>
        string.IsNullOrWhiteSpace(value) ? "" : value.Trim();

    /// <summary>"Fire/Ice" or "Fire / Ice" → "Fire // Ice" (MTGO and some CSV exports use a single slash).</summary>
    internal static string? NormalizeSplitCardName(string name)
    {
        int slash = name.IndexOf('/');
        if (slash <= 0 || slash >= name.Length - 1)
            return null;
        if (name.IndexOf('/', slash + 1) != -1)
            return null;

        var left = name[..slash].Trim();
        var right = name[(slash + 1)..].Trim();
        return left.Length == 0 || right.Length == 0 ? null : $"{left} // {right}";
    }

    private static string BuildSetNumberKey(string? set, string? number)
    {
        var normalizedSet = NormalizeKey(set);
        var normalizedNumber = NormalizeKey(number);
        if (string.IsNullOrEmpty(normalizedSet) || string.IsNullOrEmpty(normalizedNumber))
        {
            return "";
        }

        return $"{normalizedSet}|{normalizedNumber}";
    }
}

