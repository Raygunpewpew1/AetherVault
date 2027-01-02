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

    /// <summary>
    /// Price lookups and background sync may run only after startup allows them and while the
    /// card catalog is not being replaced.
    /// </summary>
    public bool CanStartPrices => PriceStartupAllowed && !MtgDatabaseUpdating;

    /// <summary>Blocks new price work and clears the startup-allowed flag.</summary>
    public void BeginMtgDatabaseUpdate()
    {
        MtgDatabaseUpdating = true;
        PriceStartupAllowed = false;
    }

    /// <summary>Catalog file is connected again; price startup still waits for <see cref="TryAllowPriceStartup"/>.</summary>
    public void MarkMtgDatabaseReady()
    {
        MtgDatabaseUpdating = false;
    }

    /// <summary>
    /// Allows price startup when the catalog is not mid-update.
    /// Returns false if the card database is currently being replaced.
    /// </summary>
    public bool TryAllowPriceStartup()
    {
        if (MtgDatabaseUpdating)
            return false;

        PriceStartupAllowed = true;
        return true;
    }
}
