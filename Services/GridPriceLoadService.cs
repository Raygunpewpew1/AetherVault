using AetherVault.Controls;

namespace AetherVault.Services;

/// <summary>
/// Loads price data for the visible card range and updates the grid in bulk.
/// </summary>
public sealed class GridPriceLoadService : IGridPriceLoadService
{
    private readonly IPriceService _priceService;

    public GridPriceLoadService(IPriceService priceService)
    {
        _priceService = priceService;
    }

    /// <inheritdoc />
    public void LoadVisiblePrices(CardGrid? grid, int start, int end, bool isCollectionGrid = false)
    {
        if (grid == null) return;
        if (!PricePreferences.PricesDataEnabled) return;
        if (isCollectionGrid && !PricePreferences.CollectionPriceDisplayEnabled) return;

        _ = Task.Run(async () =>
        {
            var uuids = new HashSet<string>();
            for (int i = start; i <= end; i++)
            {
                var card = grid.GetCardStateAt(i);
                if (card == null || card.PriceData != null) continue;
                uuids.Add(card.Id.Value);
            }

            if (uuids.Count == 0) return;

            var pricesMap = await _priceService.GetCardPricesBulkAsync(uuids);
            if (pricesMap.Count > 0)
            {
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    grid.UpdateCardPricesBulk(pricesMap);
                });
            }
        });
    }
}
