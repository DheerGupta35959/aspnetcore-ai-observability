using Microsoft.Extensions.Diagnostics.HealthChecks;
using Npgsql;

namespace AspNetCoreAIObservability.HealthChecks;

public sealed class PostgreSqlHealthCheck : IHealthCheck
{
    private readonly string? _connectionString;

    public PostgreSqlHealthCheck(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("Postgres");
    }

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(_connectionString))
            return HealthCheckResult.Degraded("PostgreSQL connection string not configured");

        try
        {
            await using var conn = new NpgsqlConnection(_connectionString);
            using var timeoutCts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(ct, timeoutCts.Token);

            await conn.OpenAsync(linkedCts.Token);
            await using var cmd = new NpgsqlCommand("SELECT 1", conn);
            var result = await cmd.ExecuteScalarAsync(linkedCts.Token);

            return result != null
                ? HealthCheckResult.Healthy("PostgreSQL reachable")
                : HealthCheckResult.Degraded("PostgreSQL returned no result");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("PostgreSQL unreachable", ex);
        }
    }
}