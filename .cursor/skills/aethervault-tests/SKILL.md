---
name: aethervault-tests
description: >-
  Add, run, or repair AetherVault xUnit tests in AetherVault.Tests. Covers the
  net10.0 test project, ProjectReference to AetherVault.Mtg, linked MAUI-app
  sources, tiny SQLite catalog fixtures, and the command that avoids the
  Android workload. Use when writing tests, fixing test compile errors, linking
  a new app source into the test project, or verifying catalog/search/deck logic.
---

# AetherVault tests

Project: `AetherVault.Tests` (`net10.0`, xUnit + Coverlet). It does **not** build the Android MAUI head.

## Run

```bash
dotnet test AetherVault.Tests/AetherVault.Tests.csproj
```

Use this instead of the solution when you do not need the Android workload.

Filter examples:

```bash
dotnet test AetherVault.Tests/AetherVault.Tests.csproj --filter FullyQualifiedName~MtgCatalogTests
dotnet test AetherVault.Tests/AetherVault.Tests.csproj --filter FullyQualifiedName~CatalogUpdateGateTests
```

## How sources get into the test project

| Code under test | How tests see it |
|---|---|
| Lookup/search/models/SQL/price queries | `ProjectReference` to `AetherVault.Mtg` |
| Pure MAUI-app logic (`GridLayoutEngine`, deck builder, import/export, `CatalogUpdateGate`, collection helpers) | `<Compile Include="..\path" Link="path" />` in `AetherVault.Tests.csproj` |

Do **not** link files that already live in `AetherVault.Mtg`.

If a test needs a new app type, add the `Compile Include` (and any dependent app files) before writing the test. Prefer testing types with few MAUI dependencies.

## What to test

- Pure logic: `MtgSearchHelper`, `GridLayoutEngine`, deck builder/validator/`DeckNextStepAdvisor`, import/export parsers, collection filters, price display
- Library catalog: open a **tiny** temp SQLite fixture like `MtgCatalogTests` (create schema, insert a few rows, `MtgCatalog.OpenAsync`)
- App gates with no UI: `CatalogUpdateGateTests`

Skip spinning up MAUI pages. If logic is trapped in a Page code-behind, extract a helper first.

## Fixture notes

- `MtgCatalogTests` creates temp SQLite files and deletes them in `DisposeAsync` (IOException is best-effort if a handle lingers)
- Catalog tests can omit prices (`Prices` stays null) or pass a prices fixture path
- Search tests should assert parameterized behavior, including `availability` / `finishes` storage quirks when those filters change

## Checklist

- [ ] Command is `dotnet test AetherVault.Tests/AetherVault.Tests.csproj`
- [ ] Library types come from the project reference
- [ ] New MAUI-app sources are linked, not copied
- [ ] Catalog tests use a tiny fixture, not the production `MTG_App_DB.zip`
- [ ] Assertions cover the behavior change, not only "does not throw"
