using System.Net;
using HealthChecks.UI.Client;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using ObservaStock.Shared;
using ObservaStock.TradingApi;

const string PriceServiceName = "PriceService";

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddObservaStockOpenTelemetry(
    "ObservaStock.TradingApi",
    builder.Configuration["OpenTelemetry:OtlpEndpoint"],
    TradingMetrics.MeterName);
builder.Services.AddSingleton<TradingMetrics>();

var priceServiceUrl = new Uri(builder.Configuration["PriceService:BaseUrl"] ?? "http://localhost:5001");

builder.Services.AddHttpClient(PriceServiceName, client =>
{
    client.BaseAddress = priceServiceUrl;
    client.Timeout = TimeSpan.FromSeconds(5);
});

// The URL check uses the HttpClient with the same name as the check, so it shares the settings above
builder.Services.AddHealthChecks()
    .AddUrlGroup(new Uri(priceServiceUrl, "/health"), name: PriceServiceName);

builder.Services.AddHealthChecksUI(settings =>
{
    settings.SetEvaluationTimeInSeconds(10);
    settings.MaximumHistoryEntriesPerEndpoint(50);
    settings.AddHealthCheckEndpoint("TradingApi", "/health");
})
.AddInMemoryStorage();

builder.Services.AddSingleton<IHealthCheckPublisher, HealthCheckMetricsPublisher>();
builder.Services.Configure<HealthCheckPublisherOptions>(options =>
{
    options.Delay = TimeSpan.FromSeconds(5);
    options.Period = TimeSpan.FromSeconds(10);
});

builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();

var app = builder.Build();

app.UseMiddleware<RequestSizeMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapPost("/api/trades", async (
    TradeRequest request,
    IHttpClientFactory httpClientFactory,
    TradingMetrics metrics,
    ILogger<Program> logger,
    CancellationToken cancellationToken) =>
{
    var errors = request.Validate(out var symbol, out var action);
    if (errors.Count > 0)
    {
        return Results.ValidationProblem(errors);
    }

    PriceResponse price;
    try
    {
        var client = httpClientFactory.CreateClient(PriceServiceName);
        using var response = await client.GetAsync($"/api/prices/{symbol}", cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return Results.Problem($"Unknown symbol '{symbol}'.", statusCode: StatusCodes.Status404NotFound);
        }

        response.EnsureSuccessStatusCode();
        price = await response.Content.ReadFromJsonAsync<PriceResponse>(cancellationToken)
            ?? throw new HttpRequestException("The price service returned an empty response.");
    }
    catch (Exception exception) when (exception is HttpRequestException
        || (exception is TaskCanceledException && !cancellationToken.IsCancellationRequested))
    {
        logger.LogError(exception, "No price available for {Symbol}", symbol);
        return Results.Problem("The price service is not available.", statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    var trade = new TradeResponse(
        Guid.NewGuid(),
        symbol,
        action.ToString(),
        request.Quantity,
        price.Price,
        price.Price * request.Quantity,
        DateTime.UtcNow,
        "Completed");

    metrics.TradePlaced(symbol, action, trade.TotalValue);
    logger.LogInformation("Trade {TradeId}: {Action} {Quantity} {Symbol} for {TotalValue} USD",
        trade.TradeId, trade.Action, trade.Quantity, trade.Symbol, trade.TotalValue);

    return Results.Ok(trade);
})
.WithName("PlaceTrade");

app.MapHealthChecks("/health", new HealthCheckOptions
{
    ResponseWriter = UIResponseWriter.WriteHealthCheckUIResponse
});
app.MapHealthChecksUI(options => options.UIPath = "/health-ui");

app.Run();
