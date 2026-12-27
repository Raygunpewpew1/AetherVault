using AetherVault.Services;

namespace AetherVault;

/// <summary>
/// UUID price lookups against an opened prices SQLite file.
/// Collection-wide totals stay in the MAUI app.
/// </summary>
public sealed class MtgPriceQueries
{
    private readonly CardPriceDatabase _database;

    internal MtgPriceQueries(CardPriceDatabase database)
    {
        _database = database;
    }

    /// <summary>Looks up paper prices for a single card UUID.</summary>
    public Task<(bool found, CardPriceData prices)> GetCardPricesAsync(string uuid) =>
        _database.GetCardPricesAsync(uuid);

    /// <summary>Looks up paper prices for multiple card UUIDs.</summary>
    public Task<Dictionary<string, CardPriceData>> GetCardPricesBulkAsync(IEnumerable<string> uuids) =>
        _database.GetCardPricesBulkAsync(uuids);

    /// <summary>Returns true when the prices database has any rows.</summary>
    public Task<bool> HasPriceDataAsync() => _database.HasPriceDataAsync();
}
