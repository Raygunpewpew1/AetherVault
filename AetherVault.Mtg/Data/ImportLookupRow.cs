namespace AetherVault.Data;

/// <summary>
/// Lightweight card metadata used for high-speed CSV import matching.
/// </summary>
public sealed class ImportLookupRow
{
    public string Uuid { get; set; } = "";
    public string Name { get; set; } = "";
    public string? FaceName { get; set; }
    public string SetCode { get; set; } = "";
    public string? SetName { get; set; }
    public string? Number { get; set; }
    public string? ScryfallId { get; set; }
    public string? AsciiName { get; set; }

    /// <summary>
    /// 0 = regular printing in a normal set; higher = promo / Secret Lair-style box set / funny / online-only / token.
    /// Name-only matches pick the lowest rank, newest release first (cheap, recognizable reprints rather than Alpha/Summer Magic).
    /// </summary>
    public int PrintingRank { get; set; }

    public string? ReleaseDate { get; set; }
}
