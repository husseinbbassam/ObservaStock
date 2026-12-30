using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace ObservaStock.Tests;

public sealed class MonitoringTests : IDisposable
{
    private readonly TradingSystem _system = new();

    public void Dispose() => _system.Dispose();

    [Fact]
    public async Task The_health_metric_has_one_series_per_check_and_follows_the_status()
    {
        await PublishHealthAsync();
        Assert.Equal(1, HealthOf("PriceService"));
        Assert.Equal(1, HealthOf("overall"));

        _system.PriceServiceIsDown = true;
        await PublishHealthAsync();
        Assert.Equal(0, HealthOf("PriceService"));
        Assert.Equal(0, HealthOf("overall"));
    }

    [Fact]
    public async Task Request_sizes_are_grouped_by_route_and_not_by_path()
    {
        await _system.Client.PostAsJsonAsync("/nope/1", new { });
        await _system.Client.PostAsJsonAsync("/nope/2", new { });
        await _system.Client.PostAsJsonAsync("/api/trades", new { symbol = "AAPL", action = "Buy", quantity = 1 });

        var series = _system.ExportMetric("http_request_payload_size");

        Assert.Equal(["/api/trades", "unmatched"], series.Select(one => one.Labels["http.route"]).Order());
        Assert.Equal(2, series.Single(one => one.Labels["http.route"] == "unmatched").Value);
    }

    [Fact]
    public async Task The_health_endpoint_reports_the_price_service()
    {
        Assert.Equal(HttpStatusCode.OK, (await _system.Client.GetAsync("/health")).StatusCode);

        _system.PriceServiceIsDown = true;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await _system.Client.GetAsync("/health")).StatusCode);
    }

    /// <summary>
    /// The health dashboard needs IdentityModel at runtime. Without that package the build passes,
    /// but the background collector fails and the dashboard stays empty.
    /// </summary>
    [Fact]
    public async Task The_health_dashboard_collects_results()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        JsonElement[]? results = null;
        while (results is null or [])
        {
            await Task.Delay(100, timeout.Token);
            results = await _system.Client.GetFromJsonAsync<JsonElement[]>("/healthchecks-api", timeout.Token);
        }

        Assert.Equal("TradingApi", results[0].GetProperty("name").GetString());
    }

    private long HealthOf(string check) =>
        Assert.Single(_system.ExportMetric("health_status"), one => one.Labels["check_name"] == check).Value;

    private async Task PublishHealthAsync()
    {
        var report = await _system.Services.GetRequiredService<HealthCheckService>().CheckHealthAsync();
        foreach (var publisher in _system.Services.GetServices<IHealthCheckPublisher>())
        {
            await publisher.PublishAsync(report, CancellationToken.None);
        }
    }
}
