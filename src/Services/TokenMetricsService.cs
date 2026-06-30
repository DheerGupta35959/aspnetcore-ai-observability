using System.Collections.Concurrent;
using AspNetCoreAIObservability.Configuration;
using AspNetCoreAIObservability.Logging;
using AspNetCoreAIObservability.Metrics;
using AspNetCoreAIObservability.Telemetry;
using Microsoft.Extensions.Options;
using Serilog.Context;

namespace AspNetCoreAIObservability.Services;

public sealed record TokenUsage(
    string Provider,
    string Model,
    string UserId,
    string Endpoint,
    int PromptTokens,
    int CompletionTokens,
    int? CachedTokens = null);

public interface ITokenMetricsService
{
    void Record(TokenUsage usage);
    IReadOnlyCollection<TokenUsage> Recent { get; }
    long TotalForUser(string userId);
    long TotalForEndpoint(string endpoint);
    long TotalForProvider(string provider);
    long TotalForModel(string model);
}

public sealed class TokenMetricsService : ITokenMetricsService
{
    private readonly ConcurrentQueue<TokenUsage> _records = new();
    private readonly ConcurrentDictionary<string, long> _byUser = new();
    private readonly ConcurrentDictionary<string, long> _byEndpoint = new();
    private readonly ConcurrentDictionary<string, long> _byProvider = new();
    private readonly ConcurrentDictionary<string, long> _byModel = new();
    private const int MaxRecords = 50_000;

    public void Record(TokenUsage usage)
    {
        _records.Enqueue(usage);
        while (_records.Count > MaxRecords && _records.TryDequeue(out _)) { }

        var total = usage.PromptTokens + usage.CompletionTokens;
        _byUser.AddOrUpdate(usage.UserId, total, (_, v) => v + total);
        _byEndpoint.AddOrUpdate(usage.Endpoint, total, (_, v) => v + total);
        _byProvider.AddOrUpdate(usage.Provider, total, (_, v) => v + total);
        _byModel.AddOrUpdate(usage.Model, total, (_, v) => v + total);

        TokenMetrics.PromptTokens.Add(usage.PromptTokens,
            new KeyValuePair<string, object?>("provider", usage.Provider),
            new KeyValuePair<string, object?>("model", usage.Model),
            new KeyValuePair<string, object?>("user", usage.UserId));

        TokenMetrics.CompletionTokens.Add(usage.CompletionTokens,
            new KeyValuePair<string, object?>("provider", usage.Provider),
            new KeyValuePair<string, object?>("model", usage.Model),
            new KeyValuePair<string, object?>("user", usage.UserId));

        TokenMetrics.TotalTokens.Add(total,
            new KeyValuePair<string, object?>("provider", usage.Provider),
            new KeyValuePair<string, object?>("model", usage.Model));

        TokenMetrics.PromptSize.Record(usage.PromptTokens,
            new KeyValuePair<string, object?>("model", usage.Model));

        if (usage.CachedTokens.HasValue)
            TokenMetrics.CachedTokens.Add(usage.CachedTokens.Value);

        System.Diagnostics.Activity.Current?
            .SetTag(TelemetryTags.Ai.PromptTokens, usage.PromptTokens)
            .SetTag(TelemetryTags.Ai.CompletionTokens, usage.CompletionTokens)
            .SetTag(TelemetryTags.Ai.TotalTokens, total);

        using (LogContext.PushProperty("Provider", usage.Provider))
        using (LogContext.PushProperty("Model", usage.Model))
        using (LogContext.PushProperty("UserId", usage.UserId))
        using (LogContext.PushProperty("Endpoint", usage.Endpoint))
        using (LogContext.PushProperty("PromptTokens", usage.PromptTokens))
        using (LogContext.PushProperty("CompletionTokens", usage.CompletionTokens))
        using (LogContext.PushProperty("TotalTokens", total))
        {
            StructuredLogger.StructuredInfo(
                "Token usage | Provider={Provider} Model={Model} User={UserId} Endpoint={Endpoint} Tokens={TotalTokens}");
        }
    }

    public IReadOnlyCollection<TokenUsage> Recent => _records.ToArray();

    public long TotalForUser(string userId) => _byUser.GetValueOrDefault(userId, 0);
    public long TotalForEndpoint(string endpoint) => _byEndpoint.GetValueOrDefault(endpoint, 0);
    public long TotalForProvider(string provider) => _byProvider.GetValueOrDefault(provider, 0);
    public long TotalForModel(string model) => _byModel.GetValueOrDefault(model, 0);
}