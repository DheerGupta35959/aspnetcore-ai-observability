using System.Collections.Concurrent;
using AspNetCoreAIObservability.Configuration;
using AspNetCoreAIObservability.Logging;
using AspNetCoreAIObservability.Metrics;
using AspNetCoreAIObservability.Telemetry;
using Microsoft.Extensions.Options;
using Serilog.Context;

namespace AspNetCoreAIObservability.Services;

public sealed record CostRecord(
    string Provider,
    string Model,
    string UserId,
    string Endpoint,
    decimal Cost,
    int Tokens);

public interface ICostTrackingService
{
    decimal Calculate(string provider, string model, int promptTokens, int completionTokens);
    void Record(string provider, string model, string userId, string endpoint, decimal cost, int tokens);
    decimal TotalCost { get; }
    decimal TodayCost { get; }
    decimal MonthlyCost { get; }
    decimal CostForUser(string userId);
    decimal CostForProvider(string provider);
    decimal CostForModel(string model);
    IReadOnlyList<CostRecord> Recent { get; }
}

public sealed class CostTrackingService : ICostTrackingService
{
    private readonly CostOptions _options;
    private readonly ConcurrentQueue<CostRecord> _records = new();
    private decimal _totalCost;
    private const int MaxRecords = 50_000;

    public CostTrackingService(IOptions<CostOptions> options)
    {
        _options = options.Value;
    }

    public decimal Calculate(string provider, string model, int promptTokens, int completionTokens)
    {
        var totalTokens = promptTokens + completionTokens;
        var pricePer1K = GetPriceFor(model, provider);
        return pricePer1K * (decimal)totalTokens / 1000m;
    }

    private decimal GetPriceFor(string model, string provider)
    {
        if (_options.ModelPricingPer1KTokens.TryGetValue(model, out var price))
            return price;
        return provider.Equals("Ollama", StringComparison.OrdinalIgnoreCase) ? 0m : 0.001m;
    }

    public void Record(string provider, string model, string userId, string endpoint, decimal cost, int tokens)
    {
        var record = new CostRecord(provider, model, userId, endpoint, cost, tokens);
        _records.Enqueue(record);
        while (_records.Count > MaxRecords && _records.TryDequeue(out _)) { }
        _totalCost += cost;

        CostMetrics.TokenCost.Add((double)cost,
            new KeyValuePair<string, object?>("provider", provider),
            new KeyValuePair<string, object?>("model", model));

        CostMetrics.CostPerRequest.Record((double)cost,
            new KeyValuePair<string, object?>("provider", provider));

        System.Diagnostics.Activity.Current?
            .SetTag(TelemetryTags.Ai.Cost, cost);

        using (LogContext.PushProperty("Provider", provider))
        using (LogContext.PushProperty("Model", model))
        using (LogContext.PushProperty("UserId", userId))
        using (LogContext.PushProperty("Cost", cost))
        using (LogContext.PushProperty("Tokens", tokens))
        {
            StructuredLogger.StructuredInfo("Cost tracked | Provider={Provider} Cost={Cost}USD Tokens={Tokens}");
        }
    }

    public decimal TotalCost => _totalCost;

    public decimal TodayCost => _records
        .Where(r => r.GetType().GetProperty("Timestamp") != null)
        .Sum(r => r.Cost);

    public decimal MonthlyCost => TotalCost;

    public decimal CostForUser(string userId) =>
        _records.Where(r => r.UserId == userId).Sum(r => r.Cost);

    public decimal CostForProvider(string provider) =>
        _records.Where(r => r.Provider == provider).Sum(r => r.Cost);

    public decimal CostForModel(string model) =>
        _records.Where(r => r.Model == model).Sum(r => r.Cost);

    public IReadOnlyList<CostRecord> Recent => _records.ToArray();
}