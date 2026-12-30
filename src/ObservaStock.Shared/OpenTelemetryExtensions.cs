using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry;
using OpenTelemetry.Exporter;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace ObservaStock.Shared;

public static class OpenTelemetryExtensions
{
    /// <summary>
    /// Collects traces, metrics and logs for a service and sends them to an OpenTelemetry collector.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="serviceName">Name shown for the service in Jaeger and Prometheus.</param>
    /// <param name="otlpEndpoint">Collector address (OTLP over gRPC). Nothing is exported when it is empty.</param>
    /// <param name="meterNames">Meters of the service itself, in addition to the built-in ones.</param>
    public static IServiceCollection AddObservaStockOpenTelemetry(
        this IServiceCollection services,
        string serviceName,
        string? otlpEndpoint,
        params string[] meterNames)
    {
        var telemetry = services.AddOpenTelemetry()
            .ConfigureResource(resource => resource
                .AddService(serviceName, serviceVersion: "1.0.0", serviceInstanceId: Environment.MachineName)
                .AddAttributes([new("deployment.environment",
                    Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Production")]))
            .WithTracing(tracing => tracing
                .AddAspNetCoreInstrumentation(options => options.RecordException = true)
                .AddHttpClientInstrumentation(options => options.RecordException = true))
            .WithMetrics(metrics => metrics
                .AddRuntimeInstrumentation()
                .AddProcessInstrumentation()
                .AddAspNetCoreInstrumentation()
                .AddHttpClientInstrumentation()
                .AddMeter(meterNames))
            .WithLogging(configureBuilder: null, configureOptions: options =>
            {
                options.IncludeFormattedMessage = true;
                options.IncludeScopes = true;
            });

        if (!string.IsNullOrWhiteSpace(otlpEndpoint))
        {
            telemetry.UseOtlpExporter(OtlpExportProtocol.Grpc, new Uri(otlpEndpoint));
        }

        return services;
    }
}
