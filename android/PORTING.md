# AetherVault Kotlin port

Parallel native Android rewrite. The MAUI app remains the working product until this tree reaches feature parity.

## Modules

| Module | Owns |
|--------|------|
| `:catalog` | MTG SQLite, search SQL, models, catalog download, prices DB |
| `:domain` | Collection, decks, import/export, deck builder |
| `:core-ui` | Theme, mana/set symbols, CardGrid, shared Compose controls |
| `:app` | Navigation, screens, Hilt, Android SQLite opener |

## Frozen contracts

- `ICardRepository`, `ITokenRepository`, `ICollectionRepository`, `IDeckRepository`
- `ICatalogLifecycleService`, `ICardSearchService`, `ICollectionService`, `IPriceService`
- Dual SQLite: MTG master read-only, collection read-write, `ATTACH ... AS col`
- Never interpolate user input into SQL
- Never write to the MTG master DB
- Collection schema stays compatible with `MyCollection.sqlite`

## Application id

Debug/parallel builds use `com.aethervault.compose` so the MAUI app (`com.aethervault.mobile`) can stay installed. Cutover can switch the id after parity.

## Local AI ownership

Safe to assign: catalog SQL/search/models, import parsers, validators, unit tests, simple list screens.

Keep here: Gradle/DI/navigation, CardGrid, image pipeline, card-detail gestures, integration review.
