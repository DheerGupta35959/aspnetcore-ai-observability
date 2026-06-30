using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using AspNetCoreAIObservability.Metrics;

namespace AspNetCoreAIObservability.Services;

public sealed record ProviderStats(
    string Provider,
    long TotalRequests,
    long Successes,
    long Failures,
    long Retries,
    long Fallbacks,
    double AvgLatencyMs,
    decimal TotalCost,
    long TotalTokens);

public interface IProviderMetricsService
{
    void RecordRequest(string provider, bool success, long elapsedMs, int? retries = null, bool fallback = false);
    IReadOnlyDictionary<string, ProviderStats> Snapshot();
    double SuccessRate(string provider);
    double FailureRate(string provider);
}

public sealed class ProviderMetricsService : IProviderMetricsService
{
    private readonly ConcurrentDictionary<string, ProviderStatsSnapshot> _stats = new();

    private sealed class ProviderStatsSnapshot
    {
        public long TotalRequests;
        public long Successes;
        public long Failures;
        public long Retries;
        public long Fallbacks;
        public long TotalElapsedMs;
        public decimal TotalCost;
        public long TotalTokens;
        public readonly object Lock = new();

        public ProviderStats ToStats(string provider) => new(
            provider,
            TotalRequests,
            Successes,
            Failures,
            Retries,
            Fallbacks,
            TotalRequests > 0 ? (double)TotalElapsedMs / TotalRequests : 0,
            TotalCost,
            TotalTokens);
    }

    public void RecordRequest(string provider, bool success, long elapsedMs, int? retries = null, bool fallback = false)
    {
        var snapshot = _stats.GetOrAdd(provider, _ => new ProviderStatsSnapshot());

        lock (snapshot.Lock)
        {
            snapshot.TotalRequests++;
            snapshot.TotalElapsedMs += elapsedMs;
            if (success) snapshot.Successes++;
            else snapshot.Failures++;
            if (retries.HasValue) snapshot.Retries += retries.Value;
            if (fallback) snapshot.Fallbacks++;
        }

        var p = new KeyValuePair<string, object?>("provider", provider);
        var e = new KeyValuePair<string, object?>("error", "true");
        var s = new KeyValuePair<string, object?>("success", success);

        ProviderMetrics.Requests.Add(1, new[] { p });
        if (success)
            ProviderMetrics.Successes.Add(1, new[] { p });
        else
            ProviderMetrics.Failures.Add(1, new[] { p, e });
        if (retries.HasValue && retries.Value > 0)
            ProviderMetrics.Retries.Add(retries.Value, new[] { p });
        if (fallback)
            ProviderMetrics.Fallbacks.Add(1, new[] { p, e });

        ProviderMetrics.ProviderLatency.Record(elapsedMs, new[] { p, s });
    }

    public IReadOnlyDictionary<string, ProviderStats> Snapshot()
        => _stats.ToDictionary(kvp => kvp.Key, kvp => kvp.Value.ToStats(kvp.Key));

    public double SuccessRate(string provider)
    {
        if (!_stats.TryGetValue(provider, out var s)) return 0;
        lock (s.Lock)
            return s.TotalRequests > 0 ? (double)s.Successes / s.TotalRequests * 100 : 0;
    }

    public double FailureRate(string provider)
    {
        if (!_stats.TryGetValue(provider, out var s)) return 0;
        lock (s.Lock)
            return s.TotalRequests > 0 ? (double)s.Failures / s.TotalRequests * 100 : 0;
    }
}