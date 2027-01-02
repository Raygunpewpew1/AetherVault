---
name: aethervault-cardgrid
description: >-
  Change AetherVault's SkiaSharp CardGrid, CardGridRenderer, GridLayoutEngine,
  visible-range price loading, and card image cache/download pipeline.
  Use when working on Search/Collection/deck add grids, SetCards, SetCollection,
  SetCollectionAsync, UpdateCardPricesBulk, GetVisibleRange, image prefetch,
  CardGrid gestures, or any proposal to replace the grid with CollectionView.
---

# AetherVault CardGrid

Search, Collection, and similar surfaces use `Controls/CardGrid` + `CardGridRenderer` (SkiaSharp `SKGLView`). Deck list rows are a separate CollectionView; do not mix those patterns.

Keep the Skia grid unless a benchmark shows `CollectionView` is faster for this card-art surface.

## Load and refresh

| Surface | Load API |
|---|---|
| Search / card arrays | `SetCards`, page with `AddCardsAsync` |
| Collection | `SetCollectionAsync` for large lists (`SetCollection` is the sync fallback) |

After replacing grid contents, async prices can disappear. Re-query `GetVisibleRange()` and reload prices on the main thread.

Visible prices: `IGridPriceLoadService.LoadVisiblePrices` → `IPriceService.GetCardPricesBulkAsync` → `CardGrid.UpdateCardPricesBulk`. Skip cards that already have `PriceData`.

`GridLayoutEngine`: `visibleEnd` = `lastRow * columns - 1` (spacing is in the `lastRow` math).

Before MTG DB replace, call `CardGrid.ResetForDatabaseReload()` so Skia/async work does not touch stale render lists.

## Images

1. `FileImageCache.TryGet`
2. On miss, `ImageDownloadService.FetchAsync` (min interval **120 ms**, cancellable)
3. Write cache (~**500 MB** cap, **90-day** retention)

`SearchViewModel` preloads **6** images ahead of the visible range. Catalog replace cancels pending downloads via `CatalogLifecycleService.PrepareForMtgDatabaseReplacementAsync`.

## Renderer / input rules

- Cache `SKPaint` / fonts on the renderer; dispose in `Dispose()`
- Guard zero width/height in `OnPaintSurface`; wrap the render path in try/catch
- Touch: `EnableTouchEvents="True"`, `e.Handled = true`, `object? sender`
- `IsDragEnabled == false` can turn a drag into a long-press
- Grid image/price updates that start on a background thread must apply on `MainThread`

Gestures live in `CardGridGestureHandler` (tested). Card-detail swipe between cards is `CardGalleryContext` + `SwipeGestureContainer`, not the grid.

## Checklist

- [ ] Large collection loads use `SetCollectionAsync`
- [ ] Visible-range prices reloaded after set/replace
- [ ] Image fetch stays on `ImageDownloadService` (do not add a second HTTP path)
- [ ] Layout math stays in `GridLayoutEngine`
- [ ] Tests for layout/gestures: `dotnet test AetherVault.Tests/AetherVault.Tests.csproj`
