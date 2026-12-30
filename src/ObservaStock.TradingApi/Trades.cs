namespace ObservaStock.TradingApi;

public enum TradeAction
{
    Buy,
    Sell
}

public sealed record TradeRequest(string? Symbol, string? Action, int Quantity)
{
    public const int MaxQuantity = 1_000_000;

    public Dictionary<string, string[]> Validate(out string symbol, out TradeAction action)
    {
        var errors = new Dictionary<string, string[]>();

        symbol = Symbol?.Trim().ToUpperInvariant() ?? "";
        if (symbol.Length is 0 or > 5 || !symbol.All(char.IsAsciiLetterUpper))
        {
            errors["symbol"] = ["Symbol must be 1 to 5 letters."];
        }

        action = default;
        if (string.Equals(Action, "Sell", StringComparison.OrdinalIgnoreCase))
        {
            action = TradeAction.Sell;
        }
        else if (!string.Equals(Action, "Buy", StringComparison.OrdinalIgnoreCase))
        {
            errors["action"] = ["Action must be 'Buy' or 'Sell'."];
        }

        if (Quantity is < 1 or > MaxQuantity)
        {
            errors["quantity"] = [$"Quantity must be between 1 and {MaxQuantity}."];
        }

        return errors;
    }
}

public sealed record TradeResponse(
    Guid TradeId,
    string Symbol,
    string Action,
    int Quantity,
    decimal Price,
    decimal TotalValue,
    DateTime Timestamp,
    string Status);

public sealed record PriceResponse(string Symbol, decimal Price, string Currency, DateTime Timestamp);
