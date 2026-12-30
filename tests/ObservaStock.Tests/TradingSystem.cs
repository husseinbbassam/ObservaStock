using System.Collections.Concurrent;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ObservaStock.PriceService;
using ObservaStock.TradingApi;
using OpenTelemetry.Metrics;

// A meter provider listens to every meter in the process, so systems running side by side would see each other's metrics
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace ObservaStock.Tests;

/// <summary>
/// Runs both services in memory. The trading API calls the real price service through its test server.
/// </summary>
public sealed class TradingSystem : IDisposable
{
    private readonly WebApplicationFactory<TradeRequest> _tradingApi;
    private readonly WebApplicationFactory<StockPrice> _priceService = new WebApplicationFactory<StockPrice>()
        .WithWebHostBuilder(builder => builder.UseSetting("OpenTelemetry:OtlpEndpoint", ""));
    private readonly SwitchableHandler _priceServiceConnection;
    private readonly List<Metric> _exported = [];

    public TradingSystem()
    {
        _priceServiceConnection = new SwitchableHandler(_priceService.Server.CreateHandler());
        _tradingApi = new WebApplicationFactory<TradeRequest>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("OpenTelemetry:OtlpEndpoint", "");
            // The health dashboard still logs while it stops, which crashes the Windows event log provider
            builder.ConfigureLogging(logging => logging.ClearProviders());
            builder.ConfigureServices(services =>
            {
                services.AddHttpClient("PriceService")
                    .ConfigurePrimaryHttpMessageHandler(() => _priceServiceConnection)
                    .SetHandlerLifetime(Timeout.InfiniteTimeSpan);
                services.ConfigureOpenTelemetryMeterProvider(metrics => metrics.AddInMemoryExporter(_exported));
            });
        });
        Client = _tradingApi.CreateClient();
    }

    public HttpClient Client { get; }

    public IServiceProvider Services => _tradingApi.Services;

    public bool PriceServiceIsDown { set => _priceServiceConnection.IsDown = value; }

    public ConcurrentQueue<Uri?> CallsToPriceService => _priceServiceConnection.Calls;

    /// <summary>Everything the exporter would send now: one entry per metric series.</summary>
    public List<Series> ExportMetric(string name)
    {
        _exported.Clear();
        Services.GetRequiredService<MeterProvider>().ForceFlush();

        var result = new List<Series>();
        foreach (var metric in _exported.Where(metric => metric.Name == name))
        {
            foreach (ref readonly var point in metric.GetMetricPoints())
            {
                var labels = new Dictionary<string, string?>();
                foreach (var tag in point.Tags)
                {
                    labels[tag.Key] = tag.Value?.ToString();
                }

                var value = metric.MetricType switch
                {
                    MetricType.Histogram => point.GetHistogramCount(),
                    MetricType.LongGauge => point.GetGaugeLastValueLong(),
                    _ => point.GetSumLong()
                };
                result.Add(new Series(labels, value));
            }
        }

        return result;
    }

    public void Dispose()
    {
        _tradingApi.Dispose();
        _priceService.Dispose();
    }

    public sealed record Series(Dictionary<string, string?> Labels, long Value);

    private sealed class SwitchableHandler(HttpMessageHandler inner) : DelegatingHandler(inner)
    {
        public bool IsDown { get; set; }

        public ConcurrentQueue<Uri?> Calls { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls.Enqueue(request.RequestUri);
            return IsDown
                ? throw new HttpRequestException("Connection refused")
                : base.SendAsync(request, cancellationToken);
        }
    }
}
