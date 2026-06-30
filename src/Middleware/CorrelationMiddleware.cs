using System.Diagnostics;

namespace AspNetCoreAIObservability.Middleware;

public sealed class CorrelationMiddleware
{
    private readonly RequestDelegate _next;
    private const string CorrelationHeader = "X-Correlation-Id";

    public CorrelationMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = context.Request.Headers.TryGetValue(CorrelationHeader, out var headerValue)
            ? headerValue.FirstOrDefault()
            : null;

        if (string.IsNullOrWhiteSpace(correlationId))
            correlationId = Activity.Current?.TraceId.ToString() ?? Guid.NewGuid().ToString("N");

        context.Items["CorrelationId"] = correlationId;
        context.TraceIdentifier = correlationId;
        context.Response.Headers.TryAdd(CorrelationHeader, correlationId);

        using var activity = Telemetry.TelemetryActivitySource.Instance
            .StartActivity("CorrelationMiddleware")
            ?.SetTag(Telemetry.TelemetryTags.Http.CorrelationId, correlationId);

        using (Serilog.Context.LogContext.PushProperty("CorrelationId", correlationId))
        {
            await _next(context);
        }
    }
}

public static class CorrelationMiddlewareExtensions
{
    public static IApplicationBuilder UseCorrelationId(this IApplicationBuilder builder)
        => builder.UseMiddleware<CorrelationMiddleware>();
}