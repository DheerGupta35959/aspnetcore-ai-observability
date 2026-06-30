namespace AspNetCoreAIObservability.Configuration;

public sealed class TelemetryOptions
{
    public const string SectionName = "Telemetry";

    public string ServiceName { get; set; } = "ai-observability";
    public string ServiceVersion { get; set; } = "1.0.0";
    public bool EnableConsoleExporter { get; set; } = false;
    public bool EnableOtlpExporter { get; set; } = true;
    public string? OtlpEndpoint { get; set; }
    public string? ApplicationInsightsConnectionString { get; set; }
    public SamplingOptions Sampling { get; set; } = new();
}

public sealed class SamplingOptions
{
    public double Probability { get; set; } = 1.0;
    public int MaxTracesPerSecond { get; set; } = 100;
}

public sealed class AiProviderOptions
{
    public const string SectionName = "AiProviders";

    public OpenAiOptions OpenAI { get; set; } = new();
    public ClaudeOptions Claude { get; set; } = new();
    public GeminiOptions Gemini { get; set; } = new();
    public OllamaOptions Ollama { get; set; } = new();
}

public sealed class OpenAiOptions
{
    public string Endpoint { get; set; } = "https://api.openai.com/v1";
    public string? ApiKey { get; set; }
    public string Model { get; set; } = "gpt-4o";
    public int RetryCount { get; set; } = 3;
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(30);
}

public sealed class ClaudeOptions
{
    public string Endpoint { get; set; } = "https://api.anthropic.com/v1";
    public string? ApiKey { get; set; }
    public string Model { get; set; } = "claude-3-5-sonnet-20241022";
    public int RetryCount { get; set; } = 3;
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(30);
}

public sealed class GeminiOptions
{
    public string Endpoint { get; set; } = "https://generativelanguage.googleapis.com/v1beta";
    public string? ApiKey { get; set; }
    public string Model { get; set; } = "gemini-2.0-flash";
    public int RetryCount { get; set; } = 3;
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(30);
}

public sealed class OllamaOptions
{
    public string Endpoint { get; set; } = "http://localhost:11434";
    public string Model { get; set; } = "llama3.2";
    public int RetryCount { get; set; } = 2;
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(60);
}

public sealed class LoggingOptions
{
    public const string SectionName = "Logging";

    public bool LogPrompts { get; set; } = true;
    public bool LogFullPrompts { get; set; } = false;
    public int MaxPromptLength { get; set; } = 500;
    public bool MaskEmails { get; set; } = true;
    public bool MaskSecrets { get; set; } = true;
    public string[] AdditionalMaskPatterns { get; set; } = [];
}

public sealed class CostOptions
{
    public const string SectionName = "CostTracking";

    public Dictionary<string, decimal> ModelPricingPer1KTokens { get; set; } = new()
    {
        ["gpt-4o"] = 0.0025m,
        ["gpt-4o-mini"] = 0.00015m,
        ["claude-3-5-sonnet-20241022"] = 0.003m,
        ["claude-3-haiku-20240307"] = 0.00025m,
        ["gemini-2.0-flash"] = 0.0001m,
        ["gemini-2.0-pro"] = 0.002m,
        ["llama3.2"] = 0m,
        ["llama3.1"] = 0m,
    };
}