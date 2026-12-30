using System.Diagnostics.Metrics;

namespace ObservaStock.TradingApi;

/// <summary>
/// The metrics of the trading API. The collector adds a prefix and the unit, so in Prometheus they are called
/// observastock_trades_placed_total, observastock_trade_value_USD, observastock_http_request_payload_size_bytes
/// and observastock_health_status.
/// </summary>
public sealed class TradingMetrics
{
    public const string MeterName = "ObservaStock.Trading";

    private readonly Counter<long> _tradesPlaced;
    private readonly Histogram<double> _tradeValue;
    private readonly Histogram<long> _requestSize;
    private readonly Gauge<int> _healthStatus;

    public TradingMetrics(IMeterFactory meterFactory)
    {
        var meter = meterFactory.Create(MeterName);
        _tradesPlaced = meter.CreateCounter<long>("trades_placed", "{trade}", "Number of trades placed");
        _tradeValue = meter.CreateHistogram<double>("trade_value", "USD", "Value of each trade in USD");
        _requestSize = meter.CreateHistogram<long>("http_request_payload_size", "By", "Size of HTTP request bodies");
        _healthStatus = meter.CreateGauge<int>("health_status", description: "1=Healthy, 0=Unhealthy, -1=Degraded");
    }

    public void TradePlaced(string symbol, TradeAction action, decimal value)
    {
        KeyValuePair<string, object?> symbolTag = new("symbol", symbol);
        KeyValuePair<string, object?> actionTag = new("action", action.ToString());

        _tradesPlaced.Add(1, symbolTag, actionTag);
        _tradeValue.Record((double)value, symbolTag, actionTag);
    }

    public void RequestReceived(string method, string route, long bytes) =>
        _requestSize.Record(bytes, new("http.method", method), new("http.route", route));

    /// <summary>
    /// The status is only the value, never a label: with a status label, every status gets its own series,
    /// and the old "Healthy" series keeps being exported after the check has failed.
    /// </summary>
    public void HealthReported(string checkName, int status) =>
        _healthStatus.Record(status, new KeyValuePair<string, object?>("check_name", checkName));
}
