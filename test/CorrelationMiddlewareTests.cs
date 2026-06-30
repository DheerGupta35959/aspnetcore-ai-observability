using AspNetCoreAIObservability.Middleware;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace AspNetCoreAIObservability.Tests;

public class CorrelationMiddlewareTests
{
    [Fact]
    public async Task ShouldGenerateCorrelationId_WhenNotProvided()
    {
        var ctx = new DefaultHttpContext();
        var middleware = new CorrelationMiddleware(_ => Task.CompletedTask);

        await middleware.InvokeAsync(ctx);

        ctx.Items["CorrelationId"].Should().NotBeNull();
        ctx.Response.Headers.Should().ContainKey("X-Correlation-Id");
    }

    [Fact]
    public async Task ShouldPropagateProvidedCorrelationId()
    {
        var ctx = new DefaultHttpContext();
        ctx.Request.Headers["X-Correlation-Id"] = "test-id-123";
        var middleware = new CorrelationMiddleware(c =>
        {
            c.Items["CorrelationId"].Should().Be("test-id-123");
            ctx.TraceIdentifier.Should().Be("test-id-123");
            return Task.CompletedTask;
        });

        await middleware.InvokeAsync(ctx);

        ctx.Response.Headers["X-Correlation-Id"].Should().Contain("test-id-123");
    }

    [Fact]
    public async Task ShouldHoldDifferentCorrelationIds_WhenRequestsDiffer()
    {
        var ctx1 = new DefaultHttpContext();
        var ctx2 = new DefaultHttpContext();

        var middleware = new CorrelationMiddleware(_ => Task.CompletedTask);

        await middleware.InvokeAsync(ctx1);
        await middleware.InvokeAsync(ctx2);

        if (ctx1.Items["CorrelationId"]?.ToString() == ctx2.Items["CorrelationId"]?.ToString())
        {
            Assert.Fail("Each request should have a unique correlation ID when not provided");
        }
    }
}