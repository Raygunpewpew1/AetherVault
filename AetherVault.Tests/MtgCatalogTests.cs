using AetherVault.Core;
using Microsoft.Data.Sqlite;

namespace AetherVault.Tests;

/// <summary>
/// Opens a tiny SQLite catalog (and prices file) through <see cref="MtgCatalog"/>.
/// Covers UUID lookup, parameterized search, and price-by-UUID.
/// </summary>
public sealed class MtgCatalogTests : IAsyncLifetime
{
    private const string BoltUuid = "bolt-uuid-1";
    private const string CounterspellUuid = "counterspell-uuid-1";
    private const string MissingUuid = "missing-uuid";

    private string _dir = "";
    private string _mtgPath = "";
    private string _pricesPath = "";

    public async Task InitializeAsync()
    {
        _dir = Path.Combine(Path.GetTempPath(), "aethervault-mtg-catalog-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
        _mtgPath = Path.Combine(_dir, "mtg.sqlite");
        _pricesPath = Path.Combine(_dir, "prices.sqlite");
        await CreateMtgFixtureAsync(_mtgPath);
        await CreatePricesFixtureAsync(_pricesPath);
    }

    public Task DisposeAsync()
    {
        try
        {
            if (Directory.Exists(_dir))
                Directory.Delete(_dir, recursive: true);
        }
        catch (IOException)
        {
            // Temp cleanup is best-effort if SQLite still holds a handle.
        }

        return Task.CompletedTask;
    }

    [Fact]
    public async Task GetCardDetailsAsync_KnownUuid_ReturnsCard()
    {
        await using var catalog = await OpenCatalogAsync(includePrices: false);

        var card = await catalog.Cards.GetCardDetailsAsync(BoltUuid);

        Assert.Equal(BoltUuid, card.Uuid);
        Assert.Equal("Lightning Bolt", card.Name);
        Assert.Equal("LEA", card.SetCode);
        Assert.Equal("Limited Edition Alpha", card.SetName);
    }

    [Fact]
    public async Task GetFullCardPackageAsync_KnownUuid_ReturnsCardWithoutLoadingRulings()
    {
        await using var catalog = await OpenCatalogAsync(includePrices: false);

        var package = await catalog.Cards.GetFullCardPackageAsync(BoltUuid);

        Assert.Single(package);
        Assert.Equal(BoltUuid, package[0].Uuid);
        Assert.Equal("Lightning Bolt", package[0].Name);
        Assert.Empty(package[0].Rulings);
    }

    [Fact]
    public async Task GetCardDetailsAsync_UnknownUuid_ReturnsEmptyCard()
    {
        await using var catalog = await OpenCatalogAsync(includePrices: false);

        var card = await catalog.Cards.GetCardDetailsAsync(MissingUuid);

        Assert.Equal("", card.Uuid);
        Assert.Equal("", card.Name);
    }

    [Fact]
    public async Task SearchAsync_NameFilter_ReturnsMatchingCard()
    {
        await using var catalog = await OpenCatalogAsync(includePrices: false);

        var page = await catalog.SearchAsync(new SearchOptions { NameFilter = "Bolt" });

        Assert.Equal(1, page.TotalCount);
        Assert.Single(page.Cards);
        Assert.Equal(BoltUuid, page.Cards[0].Uuid);
        Assert.Equal("Lightning Bolt", page.Cards[0].Name);
    }

    [Fact]
    public async Task SearchAsync_NameFilterWithSqlQuote_DoesNotMatchUnrelatedCards()
    {
        await using var catalog = await OpenCatalogAsync(includePrices: false);

        var page = await catalog.SearchAsync(new SearchOptions { NameFilter = "Bolt' OR '1'='1" });

        Assert.Equal(0, page.TotalCount);
        Assert.Empty(page.Cards);
    }

    [Fact]
    public async Task GetCardPricesAsync_KnownUuid_ReturnsRetailPrice()
    {
        await using var catalog = await OpenCatalogAsync(includePrices: true);

        Assert.NotNull(catalog.Prices);
        var (found, prices) = await catalog.Prices.GetCardPricesAsync(BoltUuid);

        Assert.True(found);
        Assert.Equal(BoltUuid, prices.Uuid);
        Assert.Equal(1.25, prices.Paper.TcgPlayer.RetailNormal.Price);
    }

    [Fact]
    public async Task GetCardPricesAsync_UnknownUuid_ReturnsNotFound()
    {
        await using var catalog = await OpenCatalogAsync(includePrices: true);

        Assert.NotNull(catalog.Prices);
        var (found, prices) = await catalog.Prices.GetCardPricesAsync(MissingUuid);

        Assert.False(found);
        Assert.Equal(0, prices.Paper.TcgPlayer.RetailNormal.Price);
    }

    [Fact]
    public async Task OpenAsync_WithoutPricesPath_LeavesPricesNull()
    {
        await using var catalog = await OpenCatalogAsync(includePrices: false);

        Assert.Null(catalog.Prices);
    }

    private Task<MtgCatalog> OpenCatalogAsync(bool includePrices) =>
        MtgCatalog.OpenAsync(new MtgCatalogOptions
        {
            MtgDatabasePath = _mtgPath,
            PricesDatabasePath = includePrices ? _pricesPath : null
        });

    private static async Task CreateMtgFixtureAsync(string path)
    {
        await using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = false
        }.ConnectionString);
        await connection.OpenAsync();

        await ExecuteAsync(connection, """
            CREATE TABLE cards (
                artist TEXT, artistIds TEXT, asciiName TEXT, attractionLights TEXT, availability TEXT, boosterTypes TEXT,
                borderColor TEXT, cardParts TEXT, colorIdentity TEXT, colorIndicator TEXT, colors TEXT, defense TEXT,
                duelDeck TEXT, edhrecRank INTEGER, edhrecSaltiness REAL, faceConvertedManaCost REAL,
                faceFlavorName TEXT, faceManaValue REAL, faceName TEXT, facePrintedName TEXT, finishes TEXT,
                flavorName TEXT, flavorText TEXT, frameEffects TEXT, frameVersion TEXT, hand TEXT,
                hasAlternativeDeckLimit INTEGER, hasContentWarning INTEGER, isAlternative INTEGER, isFullArt INTEGER,
                isFunny INTEGER, isGameChanger INTEGER, isOnlineOnly INTEGER, isOversized INTEGER, isPromo INTEGER,
                isRebalanced INTEGER, isReprint INTEGER, isReserved INTEGER, isStorySpotlight INTEGER, isTextless INTEGER,
                isTimeshifted INTEGER, keywords TEXT, language TEXT, layout TEXT, leadershipSkills TEXT, life TEXT,
                loyalty TEXT, manaCost TEXT, manaValue REAL, name TEXT, number TEXT, originalPrintings TEXT,
                originalReleaseDate TEXT, originalText TEXT, otherFaceIds TEXT, power TEXT, printedName TEXT,
                printedText TEXT, printedType TEXT, printings TEXT, producedMana TEXT, promoTypes TEXT, rarity TEXT,
                rebalancedPrintings TEXT, relatedCards TEXT, securityStamp TEXT, setCode TEXT, side TEXT, signature TEXT,
                sourceProducts TEXT, subsets TEXT, subtypes TEXT, supertypes TEXT, text TEXT, toughness TEXT, type TEXT,
                types TEXT, uuid TEXT, variations TEXT, watermark TEXT
            );
            CREATE TABLE cardIdentifiers (
                uuid TEXT, scryfallId TEXT, scryfallOracleId TEXT
            );
            CREATE TABLE cardLegalities (
                uuid TEXT, alchemy TEXT, brawl TEXT, commander TEXT, duel TEXT, future TEXT, gladiator TEXT,
                historic TEXT, legacy TEXT, modern TEXT, oathbreaker TEXT, oldschool TEXT, pauper TEXT,
                paupercommander TEXT, penny TEXT, pioneer TEXT, predh TEXT, premodern TEXT, standard TEXT,
                standardbrawl TEXT, timeless TEXT, vintage TEXT
            );
            CREATE TABLE cardPurchaseUrls (
                uuid TEXT, cardKingdom TEXT, cardKingdomFoil TEXT, cardKingdomEtched TEXT,
                cardmarket TEXT, tcgplayer TEXT, tcgplayerEtched TEXT
            );
            CREATE TABLE sets (
                code TEXT, name TEXT, releaseDate TEXT
            );
            CREATE TABLE tokens (
                artist TEXT, artistIds TEXT, asciiName TEXT, attractionLights TEXT, availability TEXT, boosterTypes TEXT,
                borderColor TEXT, colorIdentity TEXT, colorIndicator TEXT, colors TEXT, edhrecSaltiness REAL,
                faceName TEXT, finishes TEXT, flavorName TEXT, flavorText TEXT, frameEffects TEXT, frameVersion TEXT,
                isFullArt INTEGER, isFunny INTEGER, isOversized INTEGER, isPromo INTEGER, isReprint INTEGER,
                isTextless INTEGER, keywords TEXT, language TEXT, layout TEXT, manaCost TEXT, name TEXT, number TEXT,
                originalText TEXT, otherFaceIds TEXT, power TEXT, printedType TEXT, producedMana TEXT, promoTypes TEXT,
                relatedCards TEXT, securityStamp TEXT, setCode TEXT, side TEXT, signature TEXT, sourceProducts TEXT,
                subtypes TEXT, supertypes TEXT, text TEXT, toughness TEXT, type TEXT, types TEXT, uuid TEXT, watermark TEXT
            );
            CREATE TABLE tokenIdentifiers (
                uuid TEXT, scryfallId TEXT, scryfallOracleId TEXT
            );
            """);

        await ExecuteAsync(connection, """
            INSERT INTO sets (code, name, releaseDate) VALUES
                ('LEA', 'Limited Edition Alpha', '1993-08-05'),
                ('LEB', 'Limited Edition Beta', '1993-10-04');
            """);

        await InsertCardAsync(connection, BoltUuid, "Lightning Bolt", "LEA", "bolt-oracle", "{R}", 1, "Instant");
        await InsertCardAsync(connection, CounterspellUuid, "Counterspell", "LEB", "counterspell-oracle", "{U}{U}", 2, "Instant");
    }

    private static async Task InsertCardAsync(
        SqliteConnection connection,
        string uuid,
        string name,
        string setCode,
        string oracleId,
        string manaCost,
        double manaValue,
        string type)
    {
        await using var card = connection.CreateCommand();
        card.CommandText = """
            INSERT INTO cards (
                uuid, name, asciiName, faceName, setCode, side, layout, rarity, language, availability,
                manaCost, manaValue, type, colors, colorIdentity, finishes, text
            ) VALUES (
                $uuid, $name, $name, $name, $setCode, 'a', 'normal', 'common', 'English', '["paper"]',
                $manaCost, $manaValue, $type, $colors, $colors, '["nonfoil"]', $text
            );
            """;
        card.Parameters.AddWithValue("$uuid", uuid);
        card.Parameters.AddWithValue("$name", name);
        card.Parameters.AddWithValue("$setCode", setCode);
        card.Parameters.AddWithValue("$manaCost", manaCost);
        card.Parameters.AddWithValue("$manaValue", manaValue);
        card.Parameters.AddWithValue("$type", type);
        card.Parameters.AddWithValue("$colors", manaCost.Contains('R') ? "[\"R\"]" : "[\"U\"]");
        card.Parameters.AddWithValue("$text", name);
        await card.ExecuteNonQueryAsync();

        await using var ids = connection.CreateCommand();
        ids.CommandText = """
            INSERT INTO cardIdentifiers (uuid, scryfallId, scryfallOracleId)
            VALUES ($uuid, $scryfallId, $oracleId);
            """;
        ids.Parameters.AddWithValue("$uuid", uuid);
        ids.Parameters.AddWithValue("$scryfallId", uuid + "-scryfall");
        ids.Parameters.AddWithValue("$oracleId", oracleId);
        await ids.ExecuteNonQueryAsync();
    }

    private static async Task CreatePricesFixtureAsync(string path)
    {
        await using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = false
        }.ConnectionString);
        await connection.OpenAsync();

        await ExecuteAsync(connection, """
            CREATE TABLE card_prices (
                uuid       TEXT NOT NULL,
                source     TEXT NOT NULL,
                provider   TEXT NOT NULL,
                price_type TEXT NOT NULL,
                finish     TEXT NOT NULL,
                currency   TEXT NOT NULL,
                price      REAL NOT NULL,
                PRIMARY KEY (uuid, source, provider, price_type, finish)
            );
            INSERT INTO card_prices (uuid, source, provider, price_type, finish, currency, price)
            VALUES ('bolt-uuid-1', 'paper', 'tcgplayer', 'retail', 'normal', 'usd', 1.25);
            """);
    }

    private static async Task ExecuteAsync(SqliteConnection connection, string sql)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync();
    }
}
