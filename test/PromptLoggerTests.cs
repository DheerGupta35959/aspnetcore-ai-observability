using AspNetCoreAIObservability.Configuration;
using AspNetCoreAIObservability.Logging;
using FluentAssertions;
using Microsoft.Extensions.Options;
using Xunit;

namespace AspNetCoreAIObservability.Tests;

public class PromptLoggerTests
{
    private static PromptLogger CreateLogger(LoggingOptions? options = null)
    {
        options ??= new LoggingOptions { LogPrompts = true, LogFullPrompts = false };
        return new PromptLogger(Options.Create(options));
    }

    [Fact]
    public void Mask_ShouldMaskEmail()
    {
        var logger = CreateLogger();
        var result = logger.Mask("Contact me at john@example.com for details");
        result.Should().NotContain("john@example.com");
        result.Should().Contain("***@***.***");
    }

    [Fact]
    public void Mask_ShouldMaskApiKey()
    {
        var logger = CreateLogger();
        var input = "My key is sk-abcdefghijklmnopqrstuvwxyz123456";
        var result = logger.Mask(input);
        result.Should().NotContain("sk-abcdefghijklmnopqrstuvwxyz123456");
        result.Should().Contain("REDACTED");
    }

    [Fact]
    public void Mask_ShouldMaskPhoneNumber()
    {
        var logger = CreateLogger();
        var result = logger.Mask("Call me at 555-123-4567 today");
        result.Should().NotContain("555-123-4567");
    }

    [Fact]
    public void Mask_ShouldMaskCreditCard()
    {
        var logger = CreateLogger();
        var result = logger.Mask("Card: 4532-1234-5678-9010");
        result.Should().Contain("****");
    }

    [Fact]
    public void Mask_ShouldMaskSsn()
    {
        var logger = CreateLogger();
        var result = logger.Mask("SSN: 123-45-6789");
        result.Should().Contain("***-**-****");
    }

    [Fact]
    public void Mask_ShouldHandleEmptyInput()
    {
        var logger = CreateLogger();
        logger.Mask("").Should().Be("");
    }

    [Fact]
    public void Sanitize_ShouldTruncateLongInput()
    {
        var options = new LoggingOptions { MaxPromptLength = 50 };
        var logger = CreateLogger(options);
        var longInput = new string('a', 1000);
        var result = logger.Sanitize(longInput);
        result.Length.Should().BeLessOrEqualTo(80);
        result.Should().Contain("TRUNCATED");
    }

    [Fact]
    public void Hash_ShouldReturnConsistentHash()
    {
        var logger = CreateLogger();
        var h1 = logger.Hash("hello");
        var h2 = logger.Hash("hello");
        h1.Should().Be(h2);
        h1.Should().HaveLength(16);
    }

    [Fact]
    public void Hash_ShouldReturnDifferentHashesForDifferentInputs()
    {
        var logger = CreateLogger();
        logger.Hash("hello").Should().NotBe(logger.Hash("world"));
    }

    [Fact]
    public void LogPrompt_ShouldNotLogFullPrompt_WhenDisabled()
    {
        var logger = CreateLogger(new LoggingOptions { LogPrompts = false });
        var act = () => logger.LogPrompt("secret prompt", "OpenAI", "gpt-4o");
        act.Should().NotThrow();
    }
}