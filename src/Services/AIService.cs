using System.Diagnostics;
using System.Net.Http.Json;
using AspNetCoreAIObservability.Configuration;
using AspNetCoreAIObservability.Logging;
using AspNetCoreAIObservability.Telemetry;
using Microsoft.Extensions.Options;
using Polly;
using Polly.Retry;

namespace AspNetCoreAIObservability.Services;

public interface IAiService
{
    Task<AiResponse> ChatAsync(AiRequest request, CancellationToken ct);
    Task<AiEmbedding[]> EmbedAsync(string[] inputs, CancellationToken ct);
    AiProviderName Provider { get; set; }
}

public enum AiProviderName { OpenAI, Claude, Gemini, Ollama }

public sealed record AiRequest(
    string Prompt,
    string? SystemPrompt = null,
    string? Endpoint = null,
    string? UserId = null,
    int? MaxTokens = null,
    double? Temperature = null);

public sealed record AiResponse(
    string Content,
    string Provider,
    string Model,
    int PromptTokens,
    int CompletionTokens,
    long LatencyMs,
    decimal Cost);

public sealed record AiEmbedding(float[] Vector, int Tokens);

public sealed class AiService : IAiService
{
    private readonly HttpClient _http;
    private readonly AiProviderOptions _options;
    private readonly IPromptLogger _promptLogger;
    private readonly ITokenMetricsService _tokenMetrics;
    private readonly ICostTrackingService _costTracking;
    private readonly IProviderMetricsService _providerMetrics;

    public AiProviderName Provider { get; set; } = AiProviderName.OpenAI;

    public AiService(
        HttpClient http,
        IOptions<AiProviderOptions> options,
        IPromptLogger promptLogger,
        ITokenMetricsService tokenMetrics,
        ICostTrackingService costTracking,
        IProviderMetricsService providerMetrics)
    {
        _http = http;
        _options = options.Value;
        _promptLogger = promptLogger;
        _tokenMetrics = tokenMetrics;
        _costTracking = costTracking;
        _providerMetrics = providerMetrics;
    }

    public async Task<AiResponse> ChatAsync(AiRequest request, CancellationToken ct)
    {
        var providerName = Provider.ToString();
        var maxRetries = Provider switch
        {
            AiProviderName.OpenAI => _options.OpenAI.RetryCount,
            AiProviderName.Claude => _options.Claude.RetryCount,
            AiProviderName.Gemini => _options.Gemini.RetryCount,
            AiProviderName.Ollama => _options.Ollama.RetryCount,
            _ => 3
        };

        var retryPolicy = Policy
            .Handle<HttpRequestException>()
            .Or<TaskCanceledException>()
            .OrResult<HttpResponseMessage>(r => (int)r.StatusCode >= 500)
            .WaitAndRetryAsync(maxRetries, attempt => TimeSpan.FromMilliseconds(100 * Math.Pow(2, attempt)));

        var sw = Stopwatch.StartNew();
        var attempt = 0;

        using var activity = TelemetryActivitySource.StartAiActivity("chat", providerName, GetModel())?
            .SetTag(TelemetryTags.Http.Endpoint, request.Endpoint)
            .SetUserId(request.UserId);

        try
        {
            _promptLogger.LogPrompt(request.Prompt, providerName, GetModel());

            var result = await retryPolicy.ExecuteAsync(async ctInner =>
            {
                attempt++;
                var req = BuildChatRequest(Provider, request);
                var resp = await _http.SendAsync(req, ctInner);
                resp.EnsureSuccessStatusCode();
                return resp;
            }, ct);

            var responseBody = await result.Content.ReadFromJsonAsync<OpenAiChatResponse>(cancellationToken: ct)
                ?? throw new InvalidOperationException("Empty response from provider");

            sw.Stop();
            var promptTokens = responseBody.Usage?.PromptTokens ?? EstimateTokens(request.Prompt);
            var completionTokens = responseBody.Usage?.CompletionTokens ?? EstimateTokens(responseBody.GetContent());
            var cost = _costTracking.Calculate(providerName, GetModel(), promptTokens, completionTokens);

            _tokenMetrics.Record(new TokenUsage(providerName, GetModel(),
                request.UserId ?? "anonymous",
                request.Endpoint ?? "unknown",
                promptTokens, completionTokens));

            _costTracking.Record(providerName, GetModel(),
                request.UserId ?? "anonymous",
                request.Endpoint ?? "unknown",
                cost, promptTokens + completionTokens);

            _providerMetrics.RecordRequest(providerName, true, sw.ElapsedMilliseconds, attempt - 1);

            activity?.RecordTokenUsage(promptTokens, completionTokens)
                    .RecordLatency(sw.ElapsedMilliseconds)
                    .RecordAiCost(cost)
                    .AddResponseEvent(responseBody.GetContent().Length, responseBody.GetFinishReason())
                    .RecordRetry(attempt - 1, null);

            _promptLogger.LogCompletion(responseBody.GetContent(), providerName, GetModel());

            return new AiResponse(responseBody.GetContent(), providerName, GetModel(),
                promptTokens, completionTokens, sw.ElapsedMilliseconds, cost);
        }
        catch (Exception ex)
        {
            sw.Stop();
            _providerMetrics.RecordRequest(providerName, false, sw.ElapsedMilliseconds, attempt - 1);
            activity?.RecordFailure(ex.Message, true);
            throw;
        }
    }

    public async Task<AiEmbedding[]> EmbedAsync(string[] inputs, CancellationToken ct)
    {
        using var activity = TelemetryActivitySource.StartAiActivity("embedding", "OpenAI", "text-embedding-3-small");
        var sw = Stopwatch.StartNew();
        try
        {
            var embedTask = _http.PostAsJsonAsync("/v1/embeddings", new
            {
                model = "text-embedding-3-small",
                input = inputs
            }, ct);
            var resp = await embedTask;
            resp.EnsureSuccessStatusCode();
            sw.Stop();

            Metrics.ProviderMetrics.EmbeddingRequests.Add(inputs.Length);
            Metrics.LatencyMetrics.EmbeddingLatency.Record(sw.ElapsedMilliseconds);

            var data = await resp.Content.ReadFromJsonAsync<EmbeddingResponse>(cancellationToken: ct);
            return data?.Data
                .Select(d => new AiEmbedding(d.Embedding.Select(f => (float)f).ToArray(), inputs.Length))
                .ToArray() ?? [];
        }
        catch (Exception ex)
        {
            activity?.RecordFailure(ex.Message, false);
            throw;
        }
    }

    private string GetModel() => Provider switch
    {
        AiProviderName.OpenAI => _options.OpenAI.Model,
        AiProviderName.Claude => _options.Claude.Model,
        AiProviderName.Gemini => _options.Gemini.Model,
        AiProviderName.Ollama => _options.Ollama.Model,
        _ => "unknown"
    };

    private HttpRequestMessage BuildChatRequest(AiProviderName provider, AiRequest request) => provider switch
    {
        AiProviderName.OpenAI => BuildOpenAiChat(request),
        AiProviderName.Claude => BuildClaudeChat(request),
        AiProviderName.Gemini => BuildGeminiChat(request),
        AiProviderName.Ollama => BuildOllamaChat(request),
        _ => throw new NotSupportedException($"Unsupported provider: {provider}")
    };

    private HttpRequestMessage BuildOpenAiChat(AiRequest request)
    {
        var msg = new HttpRequestMessage(HttpMethod.Post, "/v1/chat/completions")
        {
            Content = JsonContent.Create(new
            {
                model = _options.OpenAI.Model,
                messages = BuildMessages(request),
                max_tokens = request.MaxTokens ?? 1024,
                temperature = request.Temperature ?? 0.7
            })
        };
        if (!string.IsNullOrEmpty(_options.OpenAI.ApiKey))
            msg.Headers.Authorization = new("Bearer", _options.OpenAI.ApiKey);
        return msg;
    }

    private HttpRequestMessage BuildClaudeChat(AiRequest request)
    {
        var msg = new HttpRequestMessage(HttpMethod.Post, "/v1/messages")
        {
            Content = JsonContent.Create(new
            {
                model = _options.Claude.Model,
                max_tokens = request.MaxTokens ?? 1024,
                messages = new[] { new { role = "user", content = request.Prompt } }
            })
        };
        if (!string.IsNullOrEmpty(_options.Claude.ApiKey))
            msg.Headers.Add("x-api-key", _options.Claude.ApiKey);
        msg.Headers.Add("anthropic-version", "2023-06-01");
        return msg;
    }

    private HttpRequestMessage BuildGeminiChat(AiRequest request)
    {
        var key = _options.Gemini.ApiKey ?? "";
        var msg = new HttpRequestMessage(HttpMethod.Post,
            $"/v1beta/models/{_options.Gemini.Model}:generateContent?key={key}")
        {
            Content = JsonContent.Create(new
            {
                contents = new[] { new { parts = new[] { new { text = request.Prompt } } } }
            })
        };
        return msg;
    }

    private HttpRequestMessage BuildOllamaChat(AiRequest request)
    {
        return new HttpRequestMessage(HttpMethod.Post, "/api/chat")
        {
            Content = JsonContent.Create(new
            {
                model = _options.Ollama.Model,
                messages = new[] { new { role = "user", content = request.Prompt } },
                stream = false
            })
        };
    }

    private static object[] BuildMessages(AiRequest request)
    {
        var list = new List<object>();
        if (!string.IsNullOrEmpty(request.SystemPrompt))
            list.Add(new { role = "system", content = request.SystemPrompt });
        list.Add(new { role = "user", content = request.Prompt });
        return list.ToArray();
    }

    private static int EstimateTokens(string text) => Math.Max(1, text.Length / 4);
}

internal sealed class OpenAiChatResponse
{
    public Choice[]? Choices { get; set; }
    public UsageInfo? Usage { get; set; }

    public string GetContent() => Choices?.FirstOrDefault()?.Message?.Content ?? string.Empty;
    public string? GetFinishReason() => Choices?.FirstOrDefault()?.FinishReason;
}

internal sealed class Choice
{
    public MessageInfo? Message { get; set; }
    public string? FinishReason { get; set; }
}

internal sealed class MessageInfo
{
    public string? Role { get; set; }
    public string? Content { get; set; }
}

internal sealed class UsageInfo
{
    public int PromptTokens { get; set; }
    public int CompletionTokens { get; set; }
    public int TotalTokens { get; set; }
}

internal sealed class EmbeddingResponse
{
    public EmbeddingDatum[] Data { get; set; } = [];
}

internal sealed class EmbeddingDatum
{
    public double[] Embedding { get; set; } = [];
    public int Index { get; set; }
}