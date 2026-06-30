using System.Diagnostics;
using AspNetCoreAIObservability.Configuration;

namespace AspNetCoreAIObservability.Telemetry;

public static class TelemetryExtensions
{
    public static Activity? SetCorrelationId(this Activity? activity, string? correlationId)
    {
        activity?.SetTag(TelemetryTags.Http.CorrelationId, correlationId ?? Activity.Current?.TraceId.ToString());
        return activity;
    }

    public static Activity? SetUserId(this Activity? activity, string? userId)
    {
        if (!string.IsNullOrEmpty(userId))
            activity?.SetTag(TelemetryTags.Http.UserId, userId);
        return activity;
    }

    public static Activity? SetEndpoint(this Activity? activity, string? endpoint)
    {
        if (!string.IsNullOrEmpty(endpoint))
            activity?.SetTag(TelemetryTags.Http.Endpoint, endpoint);
        return activity;
    }

    public static Activity? RecordAiCost(this Activity? activity, decimal cost)
    {
        activity?.SetTag(TelemetryTags.Ai.Cost, cost);
        activity?.SetTag("ai.cost_usd", cost);
        return activity;
    }

    public static Activity? RecordTokenUsage(this Activity? activity, int promptTokens, int completionTokens)
    {
        var total = promptTokens + completionTokens;
        activity?.SetTag(TelemetryTags.Ai.PromptTokens, promptTokens);
        activity?.SetTag(TelemetryTags.Ai.CompletionTokens, completionTokens);
        activity?.SetTag(TelemetryTags.Ai.TotalTokens, total);
        return activity;
    }

    public static Activity? RecordLatency(this Activity? activity, long elapsedMs)
    {
        activity?.SetTag(TelemetryTags.Ai.Latency, elapsedMs);
        return activity;
    }

    public static Activity? RecordFailure(this Activity? activity, string reason, bool retryable)
    {
        activity?.SetTag(TelemetryTags.Ai.FailureReason, reason);
        activity?.SetTag(TelemetryTags.Error.Type, "ai_error");
        activity?.SetTag(TelemetryTags.Error.Message, reason);
        activity?.SetTag(TelemetryTags.Error.Retryable, retryable);
        activity?.SetStatus(ActivityStatusCode.Error, reason);
        return activity;
    }

    public static Activity? RecordRetry(this Activity? activity, int retryCount, string? fallbackProvider)
    {
        activity?.SetTag(TelemetryTags.Ai.RetryCount, retryCount);
        if (!string.IsNullOrEmpty(fallbackProvider))
            activity?.SetTag(TelemetryTags.Ai.FallbackProvider, fallbackProvider);
        return activity;
    }

    public static Activity? AddPromptEvent(this Activity? activity, string promptHash, bool truncated, bool masked)
    {
        activity?.AddEvent(new ActivityEvent("ai.prompt_sent",
            tags: new ActivityTagsCollection
            {
                new("prompt.hash", promptHash),
                new("prompt.truncated", truncated),
                new("prompt.masked", masked)
            }));
        return activity;
    }

    public static Activity? AddResponseEvent(this Activity? activity, int contentLength, string? finishReason)
    {
        activity?.AddEvent(new ActivityEvent("ai.response_received",
            tags: new ActivityTagsCollection
            {
                new("response.content_length", contentLength),
                new("response.finish_reason", finishReason ?? "unknown")
            }));
        return activity;
    }
}