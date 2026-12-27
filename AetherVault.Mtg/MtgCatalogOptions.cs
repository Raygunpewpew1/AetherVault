namespace AetherVault;

/// <summary>
/// Paths used to open an <see cref="MtgCatalog"/>.
/// Consumers supply the SQLite files (for example from the GitHub release
/// <c>MTG_App_DB.zip</c> and the rolling prices zip). The catalog does not download them.
/// </summary>
public sealed class MtgCatalogOptions
{
    /// <summary>Absolute or relative path to the read-only MTG master SQLite file.</summary>
    public required string MtgDatabasePath { get; init; }

    /// <summary>
    /// Optional path to the prices SQLite file. When omitted, <see cref="MtgCatalog.Prices"/> is null.
    /// </summary>
    public string? PricesDatabasePath { get; init; }
}
