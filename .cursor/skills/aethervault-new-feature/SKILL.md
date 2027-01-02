---
name: aethervault-new-feature
description: >-
  Add or wire a new AetherVault MAUI feature end to end: model, repository,
  SQL, catalog/search/collection/price service, ViewModel, Page, MauiProgram,
  AppShell, and tests. Use when creating a screen, tab, modal, collection/deck
  flow, or any multi-layer app feature rather than a one-file bugfix.
---

# AetherVault new feature workflow

Follow the library boundary first (`aethervault-library-boundary`). Then implement in this order so DI and navigation stay consistent.

## Decide the home

| Work | Home |
|---|---|
| Card/token/search SQL, catalog models, price-by-UUID | `AetherVault.Mtg` |
| Collection, decks, UI, images, catalog lifecycle, price coordination | MAUI app |

## Implementation order

1. **Model** — library model for catalog data; `Models/` in the app for collection/deck entities
2. **Repository** — `I*Repository` + implementation. Catalog repos in the library; collection/decks in `Data/`
3. **SQL** — `SqlQueries` + `MtgSearchHelper` for search. Parameterize everything
4. **Service** — extend `ICardSearchService`, `ICollectionService`, `IPriceService`, or `ICatalogLifecycleService` when the UI should not talk to repos directly
5. **ViewModel** — `partial`, inherit `BaseViewModel` when you need `StatusMessage` / `StatusIsError`. Use `[ObservableProperty]`, `[RelayCommand]`
6. **Page / View** — XAML bindings, correct `xmlns`. Prefer `Border` over obsolete `Frame`
7. **DI + navigation** — `MauiProgram.cs`; tab pages are usually singleton, modals transient. Resolve modal pages from a VM with injected `IServiceProvider.GetService<TPage>()`
8. **Shell** — new tabs go in `AppShell.xaml` / `AppShell.xaml.cs`. Prefer `Application.Current!.Windows[0].Page!` or Shell over `MainPage`
9. **Tests** — pure logic and library catalog tests in `AetherVault.Tests`

## UI conventions that bite

- Search filters: `Pages/SearchFiltersPage` + `SearchFiltersViewModel`, opened via `ISearchFiltersOpener`
- Dynamic lists: `BindableLayout.ItemsSource`, not imperative view construction
- `ObservableCollection` updates from background work: `MainThread.BeginInvokeOnMainThread`
- Modal pages: `TaskCompletionSource` with `RunContinuationsAsynchronously`; `TrySetResult` in `OnDisappearing`; unsubscribe shared events there
- Card grids: `aethervault-cardgrid`, not a new `CollectionView` of card art without a benchmark
- Deck editor: `DeckDetailPage` Cards + Insights tabs; follow existing `DeckCardsTabView` selection rules

## Checklist

- [ ] Library vs app placement is correct
- [ ] Search SQL is on `MtgSearchHelper`
- [ ] Service registered by interface in `MauiProgram.cs`
- [ ] Page/VM lifetimes match similar screens (tab singleton, modal transient)
- [ ] Status uses `BaseViewModel` where the screen already has status UI
- [ ] Tests added or updated; run `dotnet test AetherVault.Tests/AetherVault.Tests.csproj`
