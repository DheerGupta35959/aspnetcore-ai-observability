using System.Diagnostics;
using Serilog;

namespace AspNetCoreAIObservability.Middleware;

public sealed class RequestLoggingMiddleware
{
    private readonly RequestDelegate _next;
    private static readonly HashSet<string> SensitiveHeaders = ["Authorization", "X-Api-Key", "Cookie"];

    public RequestLoggingMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var sw = Stopwatch.StartNew();
        var correlationId = context.Items["CorrelationId"]?.ToString() ?? "unknown";

        try
        {
            await _next(context);
            sw.Stop();

            Log.Information("HTTP {Method} {Path} responded {StatusCode} in {ElapsedMs}ms | CorrelationId: {CorrelationId}",
                context.Request.Method, context.Request.Path,
                context.Response.StatusCode, sw.ElapsedMilliseconds, correlationId);
        }
        catch (Exception ex)
        {
            sw.Stop();
            Log.Error(ex, "HTTP {Method} {Path} FAILED in {ElapsedMs}ms | CorrelationId: {CorrelationId}",
                context.Request.Method, context.Request.Path,
                sw.ElapsedMilliseconds, correlationId);
            throw;
        }
    }
}

public static class RequestLoggingMiddlewareExtensions
{
    public static IApplicationBuilder UseRequestLogging(this IApplicationBuilder builder)
        => builder.UseMiddleware<RequestLoggingMiddleware>();
}