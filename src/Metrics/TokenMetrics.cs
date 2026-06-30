using System.Diagnostics.Metrics;

namespace AspNetCoreAIObservability.Metrics;

public sealed class TokenMetrics
{
    public const string MeterName = "AI.Observability.Tokens";
    public static readonly Meter Meter = new(MeterName, "1.0.0");

    public static readonly Counter<int> PromptTokens = Meter.CreateCounter<int>(
        "ai.prompt_tokens",
        unit: "{tokens}",
        description: "Number of tokens consumed by user prompts");

    public static readonly Counter<int> CompletionTokens = Meter.CreateCounter<int>(
        "ai.completion_tokens",
        unit: "{tokens}",
        description: "Number of tokens consumed by model completions");

    public static readonly Counter<int> TotalTokens = Meter.CreateCounter<int>(
        "ai.total_tokens",
        unit: "{tokens}",
        description: "Total token consumption (prompt + completion)");

    public static readonly Counter<int> CachedTokens = Meter.CreateCounter<int>(
        "ai.cached_tokens",
        unit: "{tokens}",
        description: "Number of tokens served from cache");

    public static readonly Histogram<int> PromptSize = Meter.CreateHistogram<int>(
        "ai.prompt_size",
        unit: "{tokens}",
        description: "Distribution of prompt token counts");
}