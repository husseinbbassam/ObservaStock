namespace ObservaStock.PriceService;

public sealed record StockPrice(string Symbol, decimal Price, string Currency, DateTime Timestamp);

/// <summary>
/// The stocks this simulator knows, with a base price in USD. The prices are invented.
/// A fixed list also keeps the number of metric series small, because the symbol is a metric label.
/// </summary>
public static class StockCatalogue
{
    private static readonly Dictionary<string, decimal> BasePrices = new(StringComparer.OrdinalIgnoreCase)
    {
        ["AAPL"] = 210m,
        ["AMZN"] = 185m,
        ["GOOGL"] = 170m,
        ["MSFT"] = 420m,
        ["NVDA"] = 125m,
        ["TSLA"] = 250m
    };

    /// <summary>Returns the base price moved by up to 5% in either direction.</summary>
    public static bool TryGetPrice(string symbol, out decimal price)
    {
        if (!BasePrices.TryGetValue(symbol, out var basePrice))
        {
            price = 0;
            return false;
        }

        var change = (decimal)(Random.Shared.NextDouble() * 0.10 - 0.05);
        price = Math.Round(basePrice * (1 + change), 2);
        return true;
    }
}
