namespace AspNetCoreAIObservability.Telemetry;

public static class TelemetryTags
{
    public const string ServiceName = "ai.observability";
    public const string ServiceVersion = "1.0.0";

    public static class Ai
    {
        public const string Provider = "ai.provider";
        public const string Model = "ai.model";
        public const string Operation = "ai.operation";
        public const string PromptTokens = "ai.prompt_tokens";
        public const string CompletionTokens = "ai.completion_tokens";
        public const string TotalTokens = "ai.total_tokens";
        public const string Cost = "ai.cost";
        public const string Latency = "ai.latency_ms";
        public const string RetryCount = "ai.retry_count";
        public const string FallbackProvider = "ai.fallback_provider";
        public const string FailureReason = "ai.failure_reason";

        public static class Operations
        {
            public const string Chat = "chat";
            public const string Embedding = "embedding";
            public const string VectorSearch = "vector_search";
            public const string Rerank = "rerank";
            public const string Summarize = "summarize";
        }
    }

    public static class Http
    {
        public const string CorrelationId = "http.correlation_id";
        public const string RequestId = "http.request_id";
        public const string UserId = "http.user_id";
        public const string Endpoint = "http.endpoint";
    }

    public static class Database
    {
        public const string QueryDuration = "db.query_duration_ms";
        public const string RowsAffected = "db.rows_affected";
        public const string CacheHit = "db.cache_hit";
    }

    public static class Error
    {
        public const string Type = "error.type";
        public const string Message = "error.message";
        public const string StackTrace = "error.stack_trace";
        public const string Retryable = "error.retryable";
    }

    public static class Business
    {
        public const string TenantId = "business.tenant_id";
        public const string SessionId = "business.session_id";
        public const string PromptHash = "business.prompt_hash";
        public const string ResponseQuality = "business.response_quality";
    }
}