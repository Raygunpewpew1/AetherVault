namespace AetherVault.Constants;

/// <summary>
/// App-only constants that would otherwise drag deck-download and UI cache concerns into the lookup SDK.
/// Must not be named <c>MtgConstants</c>: partial classes cannot span assemblies, so it would hide the AetherVault.Mtg one.
/// </summary>
public static class MtgAppConstants
{
    // ── Deck Category Names ─────────────────────────────────────────

    public const string CategoryRamp = "ramp";
    public const string CategoryDraw = "draw";
    public const string CategoryRemoval = "removal";

    // ── MTGJSON Decks (catalog + individual deck download) ──────────────

    /// <summary>URL to download the full deck list catalog (zip containing DeckList.json).</summary>
    public const string MtgJsonDeckListUrl = "https://mtgjson.com/api/v5/DeckList.json.zip";
    /// <summary>Direct URL to DeckList.json (uncompressed fallback when zip fails).</summary>
    public const string MtgJsonDeckListJsonUrl = "https://mtgjson.com/api/v5/DeckList.json";
    /// <summary>Base URL for a single deck JSON. Append fileName + ".json" e.g. "Commander_2021_Arcane_Maelstrom_C21.json".</summary>
    public const string MtgJsonDeckBaseUrl = "https://mtgjson.com/api/v5/decks/";
    /// <summary>Local cache filename for the deck list catalog (stored in app data).</summary>
    public const string MtgJsonDeckListCacheFile = "DeckList.json";

    /// <summary>On-disk cache for downloaded set symbol metadata.</summary>
    public const string FileSymbolCache = "SymbolCache.json";
}
