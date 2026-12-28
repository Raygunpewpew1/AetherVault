namespace AetherVault.Services;

/// <summary>
/// Shared flags for MTG database replacement and delayed price startup.
/// Catalog lifecycle writes these; price startup reads them so the two services stay decoupled.
/// </summary>
public sealed class CatalogUpdateGate
{
    /// <summary>True from prepare-for-replace until the MTG DB reconnects; prices must not start meanwhile.</summary>
    public volatile bool MtgDatabaseUpdating;

    /// <summary>Price DB stays closed until the startup update prompt is answered (or skipped).</summary>
    public volatile bool PriceStartupAllowed;
}
