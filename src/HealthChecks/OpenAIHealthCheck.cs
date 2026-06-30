using System.Net.Http;
using AspNetCoreAIObservability.Configuration;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace AspNetCoreAIObservability.HealthChecks;

public sealed class OpenAIHealthCheck : IHealthCheck
{
    private readonly HttpClient _http;
    private readonly AiProviderOptions _options;

    public OpenAIHealthCheck(HttpClient http, IOptions<AiProviderOptions> options)
    {
        _http = http;
        _options = options.Value;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(_options.OpenAI.ApiKey))
            return HealthCheckResult.Degraded("OpenAI API key not configured");

        try
        {
            using var msg = new HttpRequestMessage(HttpMethod.Get, "/v1/models");
            msg.Headers.Authorization = new("Bearer", _options.OpenAI.ApiKey);
            using var resp = await _http.SendAsync(msg, ct);

            if (resp.IsSuccessStatusCode)
                return HealthCheckResult.Healthy("OpenAI reachable");

            return HealthCheckResult.Degraded($"OpenAI returned {resp.StatusCode}");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("OpenAI unreachable", ex);
        }
    }
}