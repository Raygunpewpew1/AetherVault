---
name: aethervault-catalog-lifecycle
description: >-
  Coordinate AetherVault startup, MTG database download/replace, CatalogUpdateGate,
  and delayed price-database startup. Use when changing LoadingViewModel,
  CatalogLifecycleService, AppDataManager downloads, DatabaseManager connect/disconnect,
  PriceService initialization, price sync, or any bug where prices start during a
  catalog update or the app hangs on the loading screen.
---

# AetherVault catalog lifecycle and price gate

Startup is owned by `ICatalogLifecycleService`. Price work is owned by `IPriceService`. They stay decoupled through `CatalogUpdateGate`.

## Startup

```
App → LoadingPage → LoadingViewModel
  → ICatalogLifecycleService.InitializeAsync()
      → AppDataManager paths
      → DatabaseManager.ConnectAsync()  // MTG RO + collection RW
  → AppShell
  → after shell: AllowPriceStartup + StartPricesInBackground (if enabled)
```

Warm collection/price caches after the shell is visible so Search is interactive first.

`AppDataManager` owns MTG DB fetch/versioning. Download URLs are generated at build (`MtgConstants.DatabaseDownloadUrl`, `PricesBundleDownloadUrl`, `PricesBundleMetaUrl`). Override with gitignored `AetherVault.Local.props`.

## CatalogUpdateGate

`CanStartPrices` is true only when `PriceStartupAllowed && !MtgDatabaseUpdating`.

| Step | Gate / service call |
|---|---|
| Catalog connected | `MarkMtgDatabaseReady()` — prices still wait |
| User finished/skipped the update prompt, or Settings opt-in | `IPriceService.AllowPriceStartup()` → `TryAllowPriceStartup()` |
| Prepare to replace MTG DB | `BeginMtgDatabaseUpdate()` (clears `PriceStartupAllowed`), cancel image downloads, `StopPricesSubsystemAsync()`, disconnect |
| Reconnect after success/fail/cancel | `InitializeAsync` / reconnect, then `MarkMtgDatabaseReady()` |
| Resume prices | only if `PricePreferences.PricesDataEnabled` and the catalog is connected |

`PriceService` must call `CanRunPriceWork()` before init/sync. Do not open the prices DB from `CatalogLifecycleService` except through `IPriceService`.

## Replace workflow

1. `PrepareForMtgDatabaseReplacementAsync()` — gate, images, prices, UI event
2. `DisconnectAsync()`
3. `AppDataManager.DownloadDatabaseAsync`
4. On success: `InitializeAsync()`, `OnDatabaseReady`, resume prices
5. On cancel/fail: reconnect the existing DB, `MarkMtgDatabaseReady()`, resume prices if allowed

Also clear grids with `CardGrid.ResetForDatabaseReload()` when the UI is about to see a replaced catalog.

SQLite `Pooling` stays off so reconnect does not fail on a leftover `ATTACH AS col`.

Price file sync can `ATTACH` a downloaded prices SQLite as `today` (`CardPriceSQLiteSync`). That is separate from collection `ATTACH AS col`.

## Checklist

- [ ] Prices cannot start while `MtgDatabaseUpdating` is true
- [ ] `PriceStartupAllowed` is false until the startup prompt path allows it
- [ ] Download path disconnects, replaces, reconnects; cancel restores the old DB
- [ ] Image downloads cancelled before replace
- [ ] Loading screen still navigates to Shell; price init stays off the critical path
- [ ] Gate tests: `dotnet test AetherVault.Tests/AetherVault.Tests.csproj --filter FullyQualifiedName~CatalogUpdateGateTests`
