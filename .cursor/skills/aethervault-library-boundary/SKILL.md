---
name: aethervault-library-boundary
description: >-
  Keep AetherVault code on the correct side of the AetherVault.Mtg library vs
  MAUI app split. Use when adding or moving card lookup, search, SQL, models,
  price-by-UUID queries, collection/deck/UI/lifecycle/image code, or when a
  change might copy library sources back into the MAUI project or into
  AetherVault.Tests linked compiles.
---

# AetherVault library vs app boundary

`AetherVault.Mtg` is a `net10.0` library. The MAUI app (`net10.0-android`) consumes it. Namespaces stay `AetherVault.Data`, `AetherVault.Models`, `AetherVault.Core`, `AetherVault.Services`, and so on.

## Put it in `AetherVault.Mtg`

- Card/token lookup, `CardRepository`, `TokenRepository`
- `MtgSearchHelper`, `SearchOptions`, `SqlQueries`, `CardMapper`
- Catalog models (`Card`, tokens, rulings, legalities)
- Price **queries** against a prices SQLite file (`CardPriceDatabase`, `MtgPriceQueries`)
- `DatabaseManager`, `MtgCatalog`, `AppDataManager` download helpers used by the library
- Schema docs: `AetherVault.Mtg/Data/DATABASE_SCHEMA.md`

SDK entry: `MtgCatalog.OpenAsync`. The library does **not** download files for SDK consumers; they pass SQLite paths.

## Keep it in the MAUI app

- UI: Pages, Views, Controls, ViewModels, `AppShell`, `MauiProgram`
- Collection and decks: `ICollectionRepository`, `IDeckRepository`, `ICollectionService`
- App services: `ICatalogLifecycleService`, `ICardSearchService`, `IPriceService`
- Image download/cache (`ImageDownloadService`, `FileImageCache`)
- Catalog lifecycle, price **coordination**, `CatalogUpdateGate`
- App-only constants/messages (`Constants/`)

`ICardSearchService` is an app wrapper around library search. New SQL still belongs in `MtgSearchHelper`.

## Do not

- Copy lookup sources from `AetherVault.Mtg` back into the MAUI project
- Link library files into `AetherVault.Tests` — tests already `ProjectReference` the library
- Put MAUI types (`Microsoft.Maui.*`, pages, Skia views) into `AetherVault.Mtg`
- Start the prices DB from library code in the MAUI app; `IPriceService` + `CatalogUpdateGate` own that

## Checklist for a new type

1. Does it read/search the MTG or prices catalog without UI? → `AetherVault.Mtg`
2. Does it mutate collection/decks, talk to the user, or coordinate downloads? → MAUI app
3. Keep existing namespaces when moving files
4. Register app services/repos in `MauiProgram.cs`
5. If tests need a MAUI-app source, add a `<Compile Include="..\..." Link="..." />` in `AetherVault.Tests.csproj` (app files only)

Usage sample for non-MAUI callers: `docs/MtgCatalogUsage.md`.
