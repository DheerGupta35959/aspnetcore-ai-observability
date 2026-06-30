using Microsoft.Extensions.Diagnostics.HealthChecks;
using StackExchange.Redis;

namespace AspNetCoreAIObservability.HealthChecks;

public sealed class RedisHealthCheck : IHealthCheck
{
    private readonly IConnectionMultiplexer? _redis;

    public RedisHealthCheck(IConnectionMultiplexer? redis = null)
    {
        _redis = redis;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        if (_redis == null)
            return HealthCheckResult.Degraded("Redis not configured");

        try
        {
            var db = _redis.GetDatabase();
            var pong = await db.PingAsync();
            return HealthCheckResult.Healthy($"Redis ping: {pong.TotalMilliseconds:F2}ms");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("Redis unreachable", ex);
        }
    }
}