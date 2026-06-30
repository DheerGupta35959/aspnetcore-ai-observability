using AspNetCoreAIObservability.Services;
using FluentAssertions;
using Xunit;

namespace AspNetCoreAIObservability.Tests;

public class TokenMetricsServiceTests
{
    [Fact]
    public void Record_ShouldStoreUsage()
    {
        var service = new TokenMetricsService();
        var usage = new TokenUsage("OpenAI", "gpt-4o", "user1", "/api/chat", 500, 200);
        service.Record(usage);
        service.Recent.Should().HaveCount(1);
    }

    [Fact]
    public void TotalForUser_ShouldAggregate()
    {
        var service = new TokenMetricsService();
        service.Record(new TokenUsage("OpenAI", "gpt-4o", "user1", "/api/chat", 500, 200));
        service.Record(new TokenUsage("OpenAI", "gpt-4o", "user1", "/api/chat", 300, 100));
        service.Record(new TokenUsage("OpenAI", "gpt-4o", "user2", "/api/chat", 1000, 500));

        service.TotalForUser("user1").Should().Be(1100);
        service.TotalForUser("user2").Should().Be(1500);
    }

    [Fact]
    public void TotalForProvider_ShouldAggregate()
    {
        var service = new TokenMetricsService();
        service.Record(new TokenUsage("OpenAI", "gpt-4o", "u1", "/api", 100, 100));
        service.Record(new TokenUsage("Claude", "claude-3", "u1", "/api", 200, 200));
        service.Record(new TokenUsage("OpenAI", "gpt-4o", "u2", "/api", 300, 300));

        service.TotalForProvider("OpenAI").Should().Be(800);
        service.TotalForProvider("Claude").Should().Be(400);
    }

    [Fact]
    public void TotalForModel_ShouldAggregate()
    {
        var service = new TokenMetricsService();
        service.Record(new TokenUsage("OpenAI", "gpt-4o", "u1", "/api", 100, 100));
        service.Record(new TokenUsage("OpenAI", "gpt-4o-mini", "u1", "/api", 500, 500));
        service.Record(new TokenUsage("OpenAI", "gpt-4o", "u2", "/api", 200, 200));

        service.TotalForModel("gpt-4o").Should().Be(600);
        service.TotalForModel("gpt-4o-mini").Should().Be(1000);
    }

    [Fact]
    public void TotalForEndpoint_ShouldAggregate()
    {
        var service = new TokenMetricsService();
        service.Record(new TokenUsage("OpenAI", "gpt-4o", "u1", "/api/chat", 100, 100));
        service.Record(new TokenUsage("OpenAI", "gpt-4o", "u1", "/api/embed", 200, 200));

        service.TotalForEndpoint("/api/chat").Should().Be(200);
        service.TotalForEndpoint("/api/embed").Should().Be(400);
    }
}