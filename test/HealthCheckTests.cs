using AspNetCoreAIObservability.HealthChecks;
using AspNetCoreAIObservability.Configuration;
using FluentAssertions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Configuration;
using Moq;
using Moq.Protected;
using System.Net;
using Xunit;

namespace AspNetCoreAIObservability.Tests;

public class HealthCheckTests
{
    [Fact]
    public async Task OpenAIHealthCheck_ShouldReturnDegraded_WhenApiKeyMissing()
    {
        var options = Options.Create(new AiProviderOptions());
        var handler = new Mock<HttpMessageHandler>();
        var client = new HttpClient(handler.Object) { BaseAddress = new Uri("https://api.openai.com") };

        var check = new OpenAIHealthCheck(client, options);
        var result = await check.CheckHealthAsync(new HealthCheckContext());

        result.Status.Should().Be(HealthStatus.Degraded);
    }

    [Fact]
    public async Task OpenAIHealthCheck_ShouldReturnHealthy_WhenReachable()
    {
        var options = Options.Create(new AiProviderOptions
        {
            OpenAI = new OpenAiOptions { ApiKey = "test-key" }
        });

        var handler = new Mock<HttpMessageHandler>();
        handler.Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(new HttpResponseMessage(HttpStatusCode.OK));

        var client = new HttpClient(handler.Object) { BaseAddress = new Uri("https://api.openai.com") };
        var check = new OpenAIHealthCheck(client, options);
        var result = await check.CheckHealthAsync(new HealthCheckContext());

        result.Status.Should().Be(HealthStatus.Healthy);
    }

    [Fact]
    public async Task RedisHealthCheck_ShouldReturnDegraded_WhenNotConfigured()
    {
        var check = new RedisHealthCheck();
        var result = await check.CheckHealthAsync(new HealthCheckContext());

        result.Status.Should().Be(HealthStatus.Degraded);
    }

    [Fact]
    public async Task PostgreSqlHealthCheck_ShouldReturnDegraded_WhenConnectionStringMissing()
    {
        var config = new ConfigurationBuilder().Build();
        var check = new PostgreSqlHealthCheck(config);
        var result = await check.CheckHealthAsync(new HealthCheckContext());

        result.Status.Should().Be(HealthStatus.Degraded);
    }
}