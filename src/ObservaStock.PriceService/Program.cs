using HealthChecks.UI.Client;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using ObservaStock.PriceService;
using ObservaStock.Shared;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddObservaStockOpenTelemetry(
    "ObservaStock.PriceService",
    builder.Configuration["OpenTelemetry:OtlpEndpoint"]);

builder.Services.AddHealthChecks();

var app = builder.Build();

app.MapGet("/api/prices/{symbol}", async (string symbol, ILogger<Program> logger, CancellationToken cancellationToken) =>
{
    if (!StockCatalogue.TryGetPrice(symbol, out var price))
    {
        return Results.Problem($"Unknown symbol '{symbol}'.", statusCode: StatusCodes.Status404NotFound);
    }

    // A random delay gives the traces and latency charts something to show
    var delayMs = Random.Shared.Next(50, 501);
    logger.LogInformation("Returning price {Price} for {Symbol} after {DelayMs} ms", price, symbol, delayMs);
    await Task.Delay(delayMs, cancellationToken);

    return Results.Ok(new StockPrice(symbol.ToUpperInvariant(), price, "USD", DateTime.UtcNow));
})
.WithName("GetStockPrice");

app.MapHealthChecks("/health", new HealthCheckOptions
{
    ResponseWriter = UIResponseWriter.WriteHealthCheckUIResponse
});

app.Run();
