using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace ObservaStock.TradingApi;

/// <summary>Publishes health check results as metrics, so that Grafana can show them over time.</summary>
public sealed class HealthCheckMetricsPublisher(TradingMetrics metrics) : IHealthCheckPublisher
{
    public Task PublishAsync(HealthReport report, CancellationToken cancellationToken)
    {
        metrics.HealthReported("overall", ToValue(report.Status));

        foreach (var (name, entry) in report.Entries)
        {
            metrics.HealthReported(name, ToValue(entry.Status));
        }

        return Task.CompletedTask;
    }

    private static int ToValue(HealthStatus status) => status switch
    {
        HealthStatus.Healthy => 1,
        HealthStatus.Degraded => -1,
        _ => 0
    };
}
