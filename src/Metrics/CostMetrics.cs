using System.Diagnostics.Metrics;

namespace AspNetCoreAIObservability.Metrics;

public sealed class CostMetrics
{
    public const string MeterName = "AI.Observability.Cost";
    public static readonly Meter Meter = new(MeterName, "1.0.0");

    public static readonly Counter<double> TokenCost = Meter.CreateCounter<double>(
        "ai.cost",
        unit: "USD",
        description: "Cost of AI token consumption in USD");

    public static readonly Histogram<double> CostPerRequest = Meter.CreateHistogram<double>(
        "ai.cost_per_request",
        unit: "USD",
        description: "Distribution of cost per AI request");

    public static readonly Counter<double> EmbeddingCost = Meter.CreateCounter<double>(
        "ai.embedding_cost",
        unit: "USD",
        description: "Cost of embedding operations");
}