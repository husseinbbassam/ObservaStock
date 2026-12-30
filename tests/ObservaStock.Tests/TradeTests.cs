using System.Net;
using System.Net.Http.Json;
using ObservaStock.TradingApi;

namespace ObservaStock.Tests;

public sealed class TradeTests : IDisposable
{
    private readonly TradingSystem _system = new();

    public void Dispose() => _system.Dispose();

    [Fact]
    public async Task A_valid_trade_is_priced_and_counted_once()
    {
        var response = await PostAsync("aapl", "buy", 10);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var trade = await response.Content.ReadFromJsonAsync<TradeResponse>();
        Assert.Equal("AAPL", trade!.Symbol);
        Assert.Equal("Buy", trade.Action);
        Assert.Equal(trade.Price * 10, trade.TotalValue);

        var series = Assert.Single(_system.ExportMetric("trades_placed"));
        Assert.Equal(1, series.Value);
        Assert.Equal("AAPL", series.Labels["symbol"]);
        Assert.Equal("Buy", series.Labels["action"]);
    }

    [Theory]
    [InlineData("AAPL", "Steal", 10)]
    [InlineData("AAPL", null, 10)]
    [InlineData("AAPL", "Sell", -5)]
    [InlineData("AAPL", "Buy", 0)]
    [InlineData("AAPL", "Buy", TradeRequest.MaxQuantity + 1)]
    [InlineData("", "Buy", 1)]
    [InlineData(null, "Buy", 1)]
    [InlineData("../../health", "Buy", 1)]
    public async Task An_invalid_trade_is_rejected_before_any_other_service_is_called(string? symbol, string? action, int quantity)
    {
        var response = await PostAsync(symbol, action, quantity);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.DoesNotContain(_system.CallsToPriceService, uri => uri!.AbsolutePath.StartsWith("/api"));
        Assert.Empty(_system.ExportMetric("trades_placed"));
    }

    [Fact]
    public async Task An_unknown_symbol_is_not_found_and_creates_no_metric()
    {
        var response = await PostAsync("ZZZZ", "Buy", 1);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Empty(_system.ExportMetric("trades_placed"));
    }

    [Fact]
    public async Task A_trade_is_unavailable_while_the_price_service_is_down()
    {
        _system.PriceServiceIsDown = true;

        var response = await PostAsync("AAPL", "Buy", 1);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Empty(_system.ExportMetric("trades_placed"));
    }

    private Task<HttpResponseMessage> PostAsync(string? symbol, string? action, int quantity) =>
        _system.Client.PostAsJsonAsync("/api/trades", new { symbol, action, quantity });
}
