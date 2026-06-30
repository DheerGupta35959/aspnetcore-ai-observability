using AspNetCoreAIObservability.Configuration;
using AspNetCoreAIObservability.Services;
using FluentAssertions;
using Microsoft.Extensions.Options;
using Xunit;

namespace AspNetCoreAIObservability.Tests;

public class CostTrackingServiceTests
{
    private static CostTrackingService CreateService(Dictionary<string, decimal>? pricing = null)
    {
        var options = new CostOptions { ModelPricingPer1KTokens = pricing ?? new() };
        return new CostTrackingService(Options.Create(options));
    }

    [Fact]
    public void Calculate_ShouldReturnDefaultPrice_ForUnknownModel()
    {
        var service = CreateService();
        service.Calculate("OpenAI", "unknown-model", 1000, 500).Should().Be(0.0015m);
    }

    [Fact]
    public void Calculate_ShouldReturnZero_ForOllamaDefault()
    {
        var service = CreateService(new() { ["llama3.2"] = 0m });
        service.Calculate("Ollama", "llama3.2", 1000, 500).Should().Be(0);
    }

    [Fact]
    public void Calculate_ShouldComputeCorrectCost_ForGpt4o()
    {
        var service = CreateService(new() { ["gpt-4o"] = 0.0025m });
        var cost = service.Calculate("OpenAI", "gpt-4o", 1000, 1000);
        cost.Should().Be(0.005m);
    }

    [Fact]
    public void Calculate_ShouldScaleWithTokens()
    {
        var service = CreateService(new() { ["gpt-4o"] = 0.0025m });
        var cost1 = service.Calculate("OpenAI", "gpt-4o", 1000, 1000);
        var cost2 = service.Calculate("OpenAI", "gpt-4o", 2000, 2000);
        cost2.Should().Be(cost1 * 2);
    }

    [Fact]
    public void Record_ShouldAccumulateTotalCost()
    {
        var service = CreateService();
        service.Record("OpenAI", "gpt-4o", "user1", "/api/chat", 0.01m, 1000);
        service.Record("OpenAI", "gpt-4o", "user2", "/api/chat", 0.02m, 2000);
        service.TotalCost.Should().Be(0.03m);
    }

    [Fact]
    public void CostForUser_ShouldReturnAccumulatedCost()
    {
        var service = CreateService();
        service.Record("OpenAI", "gpt-4o", "user1", "/api/chat", 0.10m, 1000);
        service.Record("OpenAI", "gpt-4o", "user2", "/api/chat", 0.05m, 500);
        service.CostForUser("user1").Should().Be(0.10m);
        service.CostForUser("user2").Should().Be(0.05m);
    }

    [Fact]
    public void CostForProvider_ShouldAggregate()
    {
        var service = CreateService();
        service.Record("OpenAI", "gpt-4o", "u1", "/api", 0.10m, 100);
        service.Record("OpenAI", "gpt-4o", "u2", "/api", 0.20m, 200);
        service.Record("Claude", "claude-3", "u1", "/api", 0.30m, 300);
        service.CostForProvider("OpenAI").Should().Be(0.30m);
        service.CostForProvider("Claude").Should().Be(0.30m);
    }
}