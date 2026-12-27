using AetherVault.Data;
using Dapper;
using Microsoft.Data.Sqlite;

namespace AetherVault.Services;

/// <summary>
/// SQLite database for current card price data.
/// Reads from the normalized schema (uuid, source, provider, price_type, finish, currency, price).
/// Port of TCardPriceDatabase from CardPriceDatabase.pas.
/// </summary>
public class CardPriceDatabase : IDisposable
{
    private readonly string _pricesDatabasePath;
    private SqliteConnection? _connection;
    private readonly SemaphoreSlim _lock = new(1, 1);

    /// <param name="pricesDatabasePath">Absolute path to the prices SQLite file. The host owns path resolution.</param>
    public CardPriceDatabase(string pricesDatabasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pricesDatabasePath);
        _pricesDatabasePath = pricesDatabasePath;
    }

    public bool IsConnected => _connection?.State == System.Data.ConnectionState.Open;

    /// <summary>
    /// Ensures the price database is created and connected.
    /// Schema migration is handled by CardPriceSQLiteSync on first sync.
    /// </summary>
    public async Task EnsureDatabaseAsync()
    {
        if (IsConnected) return;

        var dbPath = _pricesDatabasePath;
        var connStr = new SqliteConnectionStringBuilder
        {
            DataSource = dbPath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = false
        }.ConnectionString;

        _connection = new SqliteConnection(connStr);
        await _connection.OpenAsync();

        await _connection.ExecuteAsync(
            """
            PRAGMA journal_mode=WAL;
            PRAGMA busy_timeout=30000;
            PRAGMA temp_store=MEMORY;
            PRAGMA synchronous=OFF;
            """);

        // Create schema (no-ops if already correct; migration handled by sync)
        await ExecuteAsync(SqlQueries.CreatePricesTable);
        await ExecuteAsync(SqlQueries.CreatePricesIndex);
        await ExecuteAsync(SqlQueries.CreatePricesUuidSourceIndex);
        await ExecuteAsync(SqlQueries.CreatePricesPaperRetailIndex);

        await NormalizeLegacyPriceRowsIfNeededAsync();
    }

    /// <summary>
    /// Pre-sync rows may have mixed-case text; normalize once so WHERE clauses match partial indexes (user_version tracks this).
    /// </summary>
    private async Task NormalizeLegacyPriceRowsIfNeededAsync()
    {
        var ver = await _connection!.ExecuteScalarAsync<long>("PRAGMA user_version");
        if (ver >= 1)
            return;

        var rowCount = await _connection.ExecuteScalarAsync<long>(SqlQueries.PricesCount);
        if (rowCount > 0)
            await _connection.ExecuteAsync(SqlQueries.PricesNormalizeTextColumns);

        await _connection.ExecuteAsync("PRAGMA user_version = 1");
    }

    /// <summary>
    /// Looks up all paper price data for a single card UUID.
    /// </summary>
    public async Task<(bool found, CardPriceData prices)> GetCardPricesAsync(string uuid)
    {
        await _lock.WaitAsync();
        try
        {
            if (!IsConnected) return (false, CardPriceData.Empty);

            var currentRows = (await _connection!.QueryAsync<PriceRow>(
                SqlQueries.PricesGetByUuid, new { uuid })).ToList();

            if (currentRows.Count == 0) return (false, CardPriceData.Empty);

            return (true, new CardPriceData
            {
                Uuid = uuid,
                Paper = BuildPaperPlatform(currentRows),
                LastUpdated = DateTime.Now
            });
        }
        catch (Exception ex)
        {
            MtgLog.Error($"GetCardPrices failed for {uuid}: {ex.Message}");
            return (false, CardPriceData.Empty);
        }
        finally
        {
            _lock.Release();
        }
    }

    public class BulkPriceRow : PriceRow
    {
        public string Uuid { get; set; } = "";
    }

    /// <summary>
    /// Looks up paper price data for multiple card UUIDs.
    /// Chunks are queried in parallel using short-lived read-only connections (WAL mode allows concurrent readers).
    /// </summary>
    public async Task<Dictionary<string, CardPriceData>> GetCardPricesBulkAsync(IEnumerable<string> uuids)
    {
        // Quick guard — check connectivity and grab the DB path while holding the lock.
        string dbPath;
        await _lock.WaitAsync();
        try
        {
            if (!IsConnected) return [];
            dbPath = _pricesDatabasePath;
        }
        finally
        {
            _lock.Release();
        }

        try
        {
            var uuidList = uuids.Distinct().ToList();
            if (uuidList.Count == 0) return [];

            const int chunkSize = 500;
            var chunks = Enumerable
                .Range(0, (uuidList.Count + chunkSize - 1) / chunkSize)
                .Select(i => uuidList.Skip(i * chunkSize).Take(chunkSize).ToList())
                .ToList();

            // Run all chunks in parallel; each opens its own short-lived read-only connection.
            var chunkResults = await Task.WhenAll(chunks.Select(c => QueryChunkAsync(dbPath, c)));

            var result = new Dictionary<string, CardPriceData>(uuidList.Count);
            foreach (var chunkResult in chunkResults)
                foreach (var (rowUuid, data) in chunkResult)
                    result[rowUuid] = data;

            return result;
        }
        catch (Exception ex)
        {
            MtgLog.Error($"GetCardPricesBulk failed: {ex.Message}");
            return [];
        }
    }

    /// <summary>
    /// Loads paper prices for every distinct card UUID in the user's collection via one query (collection DB attached as col).
    /// Cards with no price rows are omitted from the dictionary (same as bulk-by-uuid).
    /// </summary>
    public async Task<Dictionary<string, CardPriceData>> GetCardPricesForCollectionAsync(string collectionDatabasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(collectionDatabasePath);

        await _lock.WaitAsync();
        try
        {
            if (!IsConnected) return [];

            await EnsureCollectionAttachedAsync(_connection!, collectionDatabasePath);

            var rows = (await _connection!.QueryAsync<BulkPriceRow>(SqlQueries.PricesGetAllForCollection)).ToList();
            var result = new Dictionary<string, CardPriceData>(StringComparer.Ordinal);
            foreach (var g in rows.GroupBy(r => r.Uuid))
            {
                result[g.Key] = new CardPriceData
                {
                    Uuid = g.Key,
                    Paper = BuildPaperPlatform(g.Cast<PriceRow>().ToList()),
                    LastUpdated = DateTime.Now
                };
            }

            return result;
        }
        catch (Exception ex)
        {
            MtgLog.Error($"GetCardPricesForCollection failed: {ex.Message}");
            return [];
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <summary>
    /// Computes collection total value directly in SQLite using provider priority and finish fallback.
    /// Expects the collection DB to be attached as alias "col" (attached on demand if needed).
    /// </summary>
    public async Task<double> GetCollectionTotalValueAsync(IReadOnlyList<PriceVendor> vendorPriority, string collectionDatabasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(collectionDatabasePath);

        if (vendorPriority.Count == 0)
            return 0;

        var providers = BuildSqlProviderNames(vendorPriority);

        await _lock.WaitAsync();
        try
        {
            if (!IsConnected) return 0;

            await EnsureCollectionAttachedAsync(_connection!, collectionDatabasePath);

            var total = await _connection!.ExecuteScalarAsync<double>(
                SqlQueries.PricesGetCollectionTotalValue,
                new
                {
                    v1 = providers[0],
                    v2 = providers[1],
                    v3 = providers[2],
                    v4 = providers[3]
                });

            return total;
        }
        catch (Exception ex)
        {
            MtgLog.Warning($"GetCollectionTotalValue failed: {ex.Message}");
            return 0;
        }
        finally
        {
            _lock.Release();
        }
    }

    private static string[] BuildSqlProviderNames(IReadOnlyList<PriceVendor> vendorPriority)
    {
        var providers = new List<string>(4);
        foreach (var vendor in vendorPriority)
        {
            var provider = ToProviderName(vendor);
            if (!providers.Contains(provider, StringComparer.Ordinal))
                providers.Add(provider);
        }

        var defaults = new[] { "tcgplayer", "cardmarket", "cardkingdom", "manapool" };
        foreach (var provider in defaults)
        {
            if (providers.Count >= 4) break;
            if (!providers.Contains(provider, StringComparer.Ordinal))
                providers.Add(provider);
        }

        while (providers.Count < 4)
            providers.Add(defaults[providers.Count]);

        return [providers[0], providers[1], providers[2], providers[3]];
    }

    private static async Task<Dictionary<string, CardPriceData>> QueryChunkAsync(string dbPath, List<string> chunk)
    {
        var connStr = new SqliteConnectionStringBuilder
        {
            DataSource = dbPath,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false
        }.ConnectionString;

        await using var conn = new SqliteConnection(connStr);
        await conn.OpenAsync();

        var dynamicParams = new DynamicParameters();
        var paramNames = new List<string>(chunk.Count);
        for (int j = 0; j < chunk.Count; j++)
        {
            var p = $"@p{j}";
            dynamicParams.Add(p, chunk[j]);
            paramNames.Add(p);
        }

        var sql = string.Format(SqlQueries.PricesGetBulkByUuids, string.Join(",", paramNames));
        var rows = await conn.QueryAsync<BulkPriceRow>(sql, dynamicParams);

        var result = new Dictionary<string, CardPriceData>();
        foreach (var g in rows.GroupBy(r => r.Uuid))
        {
            result[g.Key] = new CardPriceData
            {
                Uuid = g.Key,
                Paper = BuildPaperPlatform(g.Cast<PriceRow>().ToList()),
                LastUpdated = DateTime.Now
            };
        }

        return result;
    }

    /// <summary>
    /// Returns true if the price database has any data.
    /// </summary>
    public async Task<bool> HasPriceDataAsync()
    {
        await _lock.WaitAsync();
        try
        {
            if (!IsConnected) return false;
            var result = await _connection!.ExecuteScalarAsync<long>(SqlQueries.PricesCount);
            return result > 0;
        }
        catch
        {
            return false;
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <summary>
    /// Closes the database connection so the sync process can take exclusive write access.
    /// Call <see cref="EnsureDatabaseAsync"/> to reconnect when sync is finished.
    /// </summary>
    public async Task CloseAsync()
    {
        await _lock.WaitAsync();
        try
        {
            _connection?.Dispose();  // Dispose() calls Close() internally
            _connection = null;
        }
        finally
        {
            _lock.Release();
        }
    }

    public void Dispose()
    {
        _connection?.Close();
        _connection?.Dispose();
        _lock.Dispose();
        GC.SuppressFinalize(this);
    }

    // ── Private Row Types ─────────────────────────────────────────────

    public class PriceRow
    {
        public string Provider { get; set; } = "";
        public string PriceType { get; set; } = "";
        public string Finish { get; set; } = "";
        public string Currency { get; set; } = "";
        public double Price { get; set; }
    }

    // ── Pivot Helpers ─────────────────────────────────────────────────

    private static PaperPlatform BuildPaperPlatform(List<PriceRow> rows) => new()
    {
        TcgPlayer = BuildVendorPrices(rows, "tcgplayer"),
        Cardmarket = BuildVendorPrices(rows, "cardmarket"),
        CardKingdom = BuildVendorPrices(rows, "cardkingdom"),
        ManaPool = BuildVendorPrices(rows, "manapool")
    };

    private static VendorPrices BuildVendorPrices(List<PriceRow> rows, string provider)
    {
        var vendorRows = rows
            .Where(r => string.Equals(r.Provider, provider, StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (vendorRows.Count == 0) return VendorPrices.Empty;

        double Get(string priceType, string finish) =>
            vendorRows.FirstOrDefault(r =>
                    string.Equals(r.PriceType, priceType, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(r.Finish, finish, StringComparison.OrdinalIgnoreCase))
                ?.Price ?? 0;

        return new VendorPrices
        {
            RetailNormal = new PriceEntry(DateTime.Now, Get("retail", "normal")),
            RetailFoil = new PriceEntry(DateTime.Now, Get("retail", "foil")),
            RetailEtched = new PriceEntry(DateTime.Now, Get("retail", "etched")),
            BuylistNormal = new PriceEntry(DateTime.Now, Get("buylist", "normal")),
            BuylistEtched = new PriceEntry(DateTime.Now, Get("buylist", "etched")),
            Currency = ParseCurrency(vendorRows[0].Currency)
        };
    }

    private static PriceCurrency ParseCurrency(string s) =>
        s.Equals("EUR", StringComparison.OrdinalIgnoreCase) ? PriceCurrency.Eur : PriceCurrency.Usd;

    private static string ToProviderName(PriceVendor vendor) => vendor switch
    {
        PriceVendor.TcgPlayer => "tcgplayer",
        PriceVendor.Cardmarket => "cardmarket",
        PriceVendor.CardKingdom => "cardkingdom",
        PriceVendor.ManaPool => "manapool",
        _ => "tcgplayer"
    };

    private async Task ExecuteAsync(string sql)
    {
        await _connection!.ExecuteAsync(sql);
    }

    private static async Task EnsureCollectionAttachedAsync(SqliteConnection conn, string collectionDatabasePath)
    {
        var attached = await conn.ExecuteScalarAsync<string?>(
            "SELECT name FROM pragma_database_list WHERE name = 'col' LIMIT 1");

        if (!string.Equals(attached, "col", StringComparison.Ordinal))
        {
            var collectionDbPath = collectionDatabasePath.Replace("'", "''");
            await conn.ExecuteAsync($"ATTACH DATABASE '{collectionDbPath}' AS col");
        }
    }
}
