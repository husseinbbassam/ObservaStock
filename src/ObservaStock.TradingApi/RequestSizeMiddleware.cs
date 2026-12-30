namespace ObservaStock.TradingApi;

/// <summary>Records the size of request bodies that declare a Content-Length.</summary>
public sealed class RequestSizeMiddleware(RequestDelegate next, TradingMetrics metrics)
{
    public Task InvokeAsync(HttpContext context)
    {
        if (context.Request.ContentLength is > 0 and var size)
        {
            // The route template, not the path: callers choose the path, and every new value is a new metric series
            var route = (context.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText ?? "unmatched";
            metrics.RequestReceived(context.Request.Method, route, size);
        }

        return next(context);
    }
}
