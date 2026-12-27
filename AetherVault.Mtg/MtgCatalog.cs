using AetherVault.Core;
using AetherVault.Data;
using AetherVault.Services;

namespace AetherVault;

/// <summary>
/// Opens the MTG catalog SQLite file (and optional prices file) and exposes lookups, search, and price queries.
/// Collection, decks, images, and UI stay outside this facade.
/// </summary>
public sealed class MtgCatalog : IAsyncDisposable, IDisposable
{
    private readonly DatabaseManager _database;
    private readonly CardPriceDatabase? _priceDatabase;
    private bool _disposed;

    private MtgCatalog(
        DatabaseManager database,
        ICardRepository cards,
        ITokenRepository tokens,
        CardPriceDatabase? priceDatabase,
        MtgPriceQueries? prices)
    {
        _database = database;
        Cards = cards;
        Tokens = tokens;
        _priceDatabase = priceDatabase;
        Prices = prices;
    }

    /// <summary>Card, ruling, printing, and set lookups against the MTG master database.</summary>
    public ICardRepository Cards { get; }

    /// <summary>Token lookups against the MTG master database.</summary>
    public ITokenRepository Tokens { get; }

    /// <summary>
    /// Price lookups when <see cref="MtgCatalogOptions.PricesDatabasePath"/> was supplied; otherwise null.
    /// </summary>
    public MtgPriceQueries? Prices { get; }

    /// <summary>
    /// Opens the MTG catalog (and optional prices database) from consumer-supplied SQLite paths.
    /// </summary>
    public static async Task<MtgCatalog> OpenAsync(MtgCatalogOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrWhiteSpace(options.MtgDatabasePath);

        if (!File.Exists(options.MtgDatabasePath))
            throw new FileNotFoundException("MTG database file was not found.", options.MtgDatabasePath);

        var database = new DatabaseManager();
        CardPriceDatabase? priceDatabase = null;
        try
        {
            var connected = await database.ConnectMtgAsync(options.MtgDatabasePath);
            if (!connected)
                throw new InvalidOperationException($"Could not open MTG database '{options.MtgDatabasePath}'.");

            MtgPriceQueries? prices = null;
            if (!string.IsNullOrWhiteSpace(options.PricesDatabasePath))
            {
                if (!File.Exists(options.PricesDatabasePath))
                    throw new FileNotFoundException("Prices database file was not found.", options.PricesDatabasePath);

                priceDatabase = new CardPriceDatabase(options.PricesDatabasePath);
                await priceDatabase.EnsureDatabaseAsync();
                prices = new MtgPriceQueries(priceDatabase);
            }

            return new MtgCatalog(
                database,
                new CardRepository(database),
                new TokenRepository(database),
                priceDatabase,
                prices);
        }
        catch
        {
            priceDatabase?.Dispose();
            database.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Runs an advanced catalog search from <see cref="SearchOptions"/> with optional paging.
    /// </summary>
    /// <param name="options">Filter state. A null value uses <see cref="SearchOptions.Default"/>.</param>
    /// <param name="limit">Maximum rows to return. Values less than or equal to 0 mean no limit. Default 50.</param>
    /// <param name="offset">Rows to skip. Negative values are treated as 0.</param>
    public async Task<MtgSearchPage> SearchAsync(SearchOptions? options, int limit = 50, int offset = 0)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var searchOptions = options ?? SearchOptions.Default();
        var helper = Cards.CreateSearchHelper();
        helper.SearchCards(searchOptions.IncludeTokens);
        SearchOptionsApplier.Apply(helper, searchOptions);
        helper.OrderBy("c.name");

        if (limit > 0)
            helper.Limit(limit);
        if (offset > 0)
            helper.Offset(offset);

        var (cards, totalCount) = await Cards.SearchAdvancedWithResultTotalAsync(helper);
        return new MtgSearchPage(cards, totalCount);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _priceDatabase?.Dispose();
        _database.Dispose();
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;
        _priceDatabase?.Dispose();
        await _database.DisconnectAsync();
        _database.Dispose();
    }
}
