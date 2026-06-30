using System.Diagnostics.Metrics;

namespace AspNetCoreAIObservability.Metrics;

public sealed class LatencyMetrics
{
    public const string MeterName = "AI.Observability.Latency";
    public static readonly Meter Meter = new(MeterName, "1.0.0");

    public static readonly Histogram<double> TotalLatency = Meter.CreateHistogram<double>(
        "ai.latency_total",
        unit: "ms",
        description: "End-to-end AI request latency");

    public static readonly Histogram<double> EmbeddingLatency = Meter.CreateHistogram<double>(
        "ai.latency.embedding",
        unit: "ms",
        description: "Embedding generation latency");

    public static readonly Histogram<double> VectorSearchLatency = Meter.CreateHistogram<double>(
        "ai.latency.vector_search",
        unit: "ms",
        description: "Vector search latency");

    public static readonly Histogram<double> LlmLatency = Meter.CreateHistogram<double>(
        "ai.latency.llm",
        unit: "ms",
        description: "LLM inference latency");

    public static readonly Histogram<double> FormattingLatency = Meter.CreateHistogram<double>(
        "ai.latency.formatting",
        unit: "ms",
        description: "Response formatting latency");
}