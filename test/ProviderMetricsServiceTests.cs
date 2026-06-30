using AspNetCoreAIObservability.Services;
using FluentAssertions;
using Xunit;

namespace AspNetCoreAIObservability.Tests;

public class ProviderMetricsServiceTests
{
    [Fact]
    public void RecordRequest_ShouldTrackSuccesses()
    {
        var service = new ProviderMetricsService();
        service.RecordRequest("OpenAI", true, 100);
        service.RecordRequest("OpenAI", true, 200);
        service.RecordRequest("OpenAI", false, 500);

        var snapshot = service.Snapshot();
        snapshot["OpenAI"].TotalRequests.Should().Be(3);
        snapshot["OpenAI"].Successes.Should().Be(2);
        snapshot["OpenAI"].Failures.Should().Be(1);
    }

    [Fact]
    public void SuccessRate_ShouldComputeCorrectPercentage()
    {
        var service = new ProviderMetricsService();
        for (int i = 0; i < 9; i++) service.RecordRequest("Claude", true, 100);
        service.RecordRequest("Claude", false, 200);

        service.SuccessRate("Claude").Should().BeApproximately(90.0, 0.1);
    }

    [Fact]
    public void FailureRate_ShouldComputeCorrectPercentage()
    {
        var service = new ProviderMetricsService();
        for (int i = 0; i < 8; i++) service.RecordRequest("Ollama", true, 100);
        service.RecordRequest("Ollama", false, 200);
        service.RecordRequest("Ollama", false, 200);

        service.FailureRate("Ollama").Should().BeApproximately(20.0, 0.1);
    }

    [Fact]
    public void AvgLatency_ShouldComputeAverage()
    {
        var service = new ProviderMetricsService();
        service.RecordRequest("OpenAI", true, 100);
        service.RecordRequest("OpenAI", true, 200);
        service.RecordRequest("OpenAI", true, 300);

        service.Snapshot()["OpenAI"].AvgLatencyMs.Should().Be(200);
    }

    [Fact]
    public void RecordRequest_ShouldTrackRetriesAndFallbacks()
    {
        var service = new ProviderMetricsService();
        service.RecordRequest("OpenAI", true, 100, retries: 2, fallback: true);

        var snapshot = service.Snapshot();
        snapshot["OpenAI"].Retries.Should().Be(2);
        snapshot["OpenAI"].Fallbacks.Should().Be(1);
    }

    [Fact]
    public void SuccessRate_ShouldReturnZero_WhenNoRequests()
    {
        var service = new ProviderMetricsService();
        service.SuccessRate("Unknown").Should().Be(0);
    }
}