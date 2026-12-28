# Using the MTG lookup library

`AetherVault.Mtg` is a .NET library that reads the same Magic card database the Android app uses. You can open that database from a console app, a test, or another .NET tool. You do not need the MAUI UI.

The library does **not** download files. You supply the SQLite files yourself:

- Card database: unzip `MTG_App_DB.zip` from the [latest GitHub release](https://github.com/Raygunpewpew1/AetherVault/releases/latest).
- Prices (optional): unzip the rolling prices bundle (`AetherVault_Prices.sqlite.zip`).

Collection tracking, decks, image download, and screens stay in the Android app.

## Open, look up a card, search, and read prices

```csharp
using AetherVault;
using AetherVault.Core;

await using var catalog = await MtgCatalog.OpenAsync(new MtgCatalogOptions
{
    MtgDatabasePath = @"C:\data\AllPrintings.sqlite",
    PricesDatabasePath = @"C:\data\prices.sqlite" // leave this out if you only need card data
});

// Look up one printing by its MTGJSON UUID
var card = await catalog.Cards.GetCardDetailsAsync("the-card-uuid");
Console.WriteLine($"{card.Name} ({card.SetCode})");

// Search by name (and other filters on SearchOptions)
var page = await catalog.SearchAsync(new SearchOptions { NameFilter = "Lightning Bolt" }, limit: 50, offset: 0);
Console.WriteLine($"{page.TotalCount} matches; first page has {page.Cards.Length} cards");

// Prices are available only when you opened a prices file
if (catalog.Prices is not null)
{
    var (found, prices) = await catalog.Prices.GetCardPricesAsync(card.Uuid);
    if (found)
        Console.WriteLine($"TCGplayer normal: {prices.Paper.TcgPlayer.RetailNormal.Price}");
}
```

`SearchAsync` uses the same parameterized search helpers as the app. Pass `limit` and `offset` to page through results. `page.TotalCount` is the full match count, not just the current page.

## What stays in the Android app

The MAUI project still owns startup, downloads, collection storage, decks, and UI. `MauiProgram` registers `DatabaseManager`, the repositories, and the app services for catalog lifecycle, search, collection, and prices. Those data types come from `AetherVault.Mtg`. Catalog lifecycle stays in the MAUI app because it coordinates images, collection updates, and database replacement.
