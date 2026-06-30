using System.Diagnostics.Metrics;

namespace AspNetCoreAIObservability.Metrics;

public sealed class ProviderMetrics
{
    public const string MeterName = "AI.Observability.Provider";
    public static readonly Meter Meter = new(MeterName, "1.0.0");

    public static readonly Counter<int> Requests = Meter.CreateCounter<int>(
        "ai.provider.requests",
        unit: "{requests}",
        description: "Total requests per provider");

    public static readonly Counter<int> Successes = Meter.CreateCounter<int>(
        "ai.provider.successes",
        unit: "{requests}",
        description: "Successful requests per provider");

    public static readonly Counter<int> Failures = Meter.CreateCounter<int>(
        "ai.provider.failures",
        unit: "{requests}",
        description: "Failed requests per provider");

    public static readonly Counter<int> Retries = Meter.CreateCounter<int>(
        "ai.provider.retries",
        unit: "{retries}",
        description: "Retry attempts per provider");

    public static readonly Counter<int> Fallbacks = Meter.CreateCounter<int>(
        "ai.provider.fallbacks",
        unit: "{fallbacks}",
        description: "Fallback invocations per provider");

    public static readonly Histogram<double> ProviderLatency = Meter.CreateHistogram<double>(
        "ai.provider.latency",
        unit: "ms",
        description: "Provider-specific latency");

    public static readonly Counter<int> EmbeddingRequests = Meter.CreateCounter<int>(
        "ai.embedding.requests",
        unit: "{requests}",
        description: "Total embedding requests");

    public static readonly Counter<int> SummaryCount = Meter.CreateCounter<int>(
        "ai.summaries.generated",
        unit: "{summaries}",
        description: "Number of summaries generated");
}