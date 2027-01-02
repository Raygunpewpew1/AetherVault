---
name: aethervault-catalog-sqlite
description: >-
  Work with AetherVault's dual SQLite catalog: read-only MTG master DB, read-write
  collection DB, ATTACH AS col, MtgSearchHelper parameterized search, FTS, schema
  quirks, and Dapper/Microsoft.Data.Sqlite access through DatabaseManager.
  Use when writing or debugging card/token/search/collection SQL, adding filters,
  mapping Card columns, joining col.my_collection, opening MtgCatalog, or touching
  CardRepository, TokenRepository, SqlQueries, CardMapper, or DatabaseManager.
---

# AetherVault catalog SQLite

Lookup, search SQL, models, and price-by-UUID queries live in `AetherVault.Mtg`. Collection writes live in the MAUI app (`CollectionRepository`, `DeckRepository`).

## Hard rules

- Never write to the MTG master DB. Collection DB is the only writable catalog.
- Never interpolate user input into SQL. Add search predicates only on `MtgSearchHelper` (`AetherVault.Mtg/Data/MTGSearchHelper.cs`).
- Always go through `DatabaseManager` leases/locks. Do not open ad-hoc `SqliteConnection`s against the app DBs.
- Keep `Pooling = false` on SQLite connections. Pooled MTG handles can keep `ATTACH AS col` and fail the next attach with "database col is already in use".
- Prefer Dapper `ExecuteAsync` / `QueryAsync` on `SqliteConnection`. `ExecuteReaderAsync` returns `DbDataReader`.
- Filter and sort large sets in SQLite, not in-memory LINQ.

## Which API to use

| Caller | Open path |
|---|---|
| MAUI app | `DatabaseManager.ConnectAsync(mtgPath, collectionPath, schemaMarkerDir)` — MTG read-only + collection read-write, collection attached as `col` |
| SDK / library tests | `MtgCatalog.OpenAsync` → `ConnectMtgAsync` only. No collection DB. See `docs/MtgCatalogUsage.md` |
| Collection joins | `col.my_collection` (and similar) on the MTG connection after `ConnectAsync` |

Reads: `WithMtgReadAsync`. Collection writes: `WithCollectionAsync` / `RunWithCollectionLockAsync`. Full connected work: `WithConnectedAsync`.

## Search workflow

1. Start from `ICardSearchService.CreateSearchHelper()` in the app, or `new MtgSearchHelper()` in the library.
2. Choose a base: `SearchCards(includeTokens)`, `SearchMyCollection()`, or `SearchSets()`.
3. Add `Where*` predicates. Reuse an existing helper when one already matches the filter.
4. Page with `Limit` / `Offset` (app page size is 50). Use `Build()` or `BuildWithResultTotal()` (card search only).
5. Execute through the repository / `ICardSearchService.ExecuteSearchAsync`.

`SearchMyCollection` requires `HasCollectionAttached`. UUID lookups that must hit cards and tokens use `SqlQueries.BaseCardsAndTokens`. Align `UNION ALL` columns and pad missing fields with `NULL AS …`.

FTS: `WhereFts` + `OrderByFtsRelevance` when `ICatalogLifecycleService.IsFtsAvailableAsync()` is true.

## Schema quirks

Read these before changing filters or mappers:

- `docs/MTGSQLiteCardsSchemaNotes.md` — `availability`, `finishes`, `keywords` may be JSON arrays **or** comma-separated text. Do not assume `json_valid(...) = 1`.
- `AetherVault.Mtg/Data/DATABASE_SCHEMA.md` — table/column list.
- New card columns: map them in `AetherVault.Mtg/Data/CardMapper.cs`.
- `IsFoil` / `IsNonFoil` treat `finishes` as tokens so `nonfoil` is not foil.

`WhereAvailabilityAny` / `WhereFinishesAny` / `WhereKeywordTermsAll` already handle both storage shapes. Copy that matching style for new multi-value text columns.

## Checklist

- [ ] Code is in `AetherVault.Mtg` if it is lookup/search/SQL/price-query
- [ ] Predicates are parameterized on `MtgSearchHelper`
- [ ] MTG DB stays read-only
- [ ] Cross-DB SQL uses `col.` only when collection is attached
- [ ] Tests: `dotnet test AetherVault.Tests/AetherVault.Tests.csproj` (see `MtgCatalogTests` for a tiny SQLite fixture)
