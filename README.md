# AspNetCoreAIObservability

Production-grade AI observability for ASP.NET Core — monitor prompts, tokens, cost, latency, provider health, and distributed traces across OpenAI, Claude, Gemini, and Ollama.

Authored by [Dheer Gupta](https://dheergupta.in) — Senior ASP.NET Core Architect, SRE & Platform Engineer.

## Why AI Observability Is Different

Traditional monitoring asks **"Did it fail?"**  
AI monitoring asks **"Why did the model generate that answer?"**

| Dimension | Traditional | AI |
|-----------|-------------|-----|
| Outputs | Deterministic | Probabilistic |
| Cost | Fixed (compute) | Variable (per token) |
| Latency | Predictable | Highly variable (model, provider, cache) |
| Failures | Hard errors | Degraded quality, hallucinations, timeouts |
| Behavior | Known | Emergent, provider-dependent |

## Architecture

```
Client → ASP.NET Core API → Correlation Middleware → AI Service Layer
                                                          │
                          ┌────────────────────────────────┼──────────────────┐
                          ▼                                ▼                  ▼
                    OpenAI / Claude                  Gemini / Ollama    Vector DB
                          │                                │                  │
                          └────────────────────────────────┼──────────────────┘
                                                           │
                                                    OpenTelemetry
                                                           │
                                            ┌──────────────┼──────────────┐
                                            ▼              ▼              ▼
                                      Prometheus       Seq / AppInsights  Grafana
                                      (metrics)        (traces + logs)   (dashboards)
```

## Stack

| Layer | Tool |
|-------|------|
| Framework | .NET 9 ASP.NET Core |
| Tracing | OpenTelemetry ActivitySource |
| Metrics | OpenTelemetry Metrics API (Prometheus) |
| Logging | Serilog (structured JSON) |
| Exports | Seq, Azure App Insights, OTLP, Console |
| Storage | Prometheus, PostgreSQL, Redis |
| Dashboards | Grafana (provisioned) |
| Health | ASP.NET Core Health Checks |
| Alerts | Prometheus AlertManager rules |

## Structure

```
Controllers/       ChatController — AI chat endpoint with observability
Middleware/        CorrelationId propagation + request logging
Services/          AI service, token metrics, cost tracking, provider stats
Logging/           Structured logger + prompt logger (masking, hashing, truncation)
Telemetry/         ActivitySource, tags, span extensions
Metrics/           Custom OTEL metrics: tokens, cost, latency, provider
HealthChecks/      OpenAI, Redis, PostgreSQL connectivity checks
Dashboards/        Grafana JSON (AI overview, tokens, cost, providers)
Configuration/     Options classes for telemetry, providers, cost tables
Docker/            Dockerfile, compose, Prometheus, OTEL collector, Grafana provisioning
Tests/             xUnit + Moq unit tests
```

## Endpoints

### POST /api/chat
Send a prompt, get structured observability back.

**Request:**
```json
{ "prompt": "Explain quantum computing", "userId": "alice" }
```

**Response:**
```json
{
  "content": "...",
  "provider": "OpenAI",
  "model": "gpt-4o",
  "promptTokens": 45,
  "completionTokens": 312,
  "latencyMs": 1450,
  "cost": 0.0008925,
  "correlationId": "a1b2c3d4e5f6..."
}
```

Headers: `X-Correlation-Id` (input/output)

### GET /health
Combined health (OpenAI, Redis, PostgreSQL).

### GET /metrics
Prometheus scrape endpoint — OpenTelemetry metrics at `/metrics`.

## Metrics Exported

| Metric | Type | Labels |
|--------|------|--------|
| `ai_provider_requests_total` | Counter | provider |
| `ai_provider_successes_total` | Counter | provider |
| `ai_provider_failures_total` | Counter | provider, error |
| `ai_provider_retries_total` | Counter | provider |
| `ai_provider_fallbacks_total` | Counter | provider |
| `ai_provider_latency_ms` | Histogram | provider, success |
| `ai_prompt_tokens_total` | Counter | provider, model, user |
| `ai_completion_tokens_total` | Counter | provider, model, user |
| `ai_total_tokens_total` | Counter | provider, model |
| `ai_cost_total` | Counter | provider, model |
| `ai_cost_per_request` | Histogram | provider |
| `ai_latency_total_ms` | Histogram | — |
| `ai_latency_{stage}_ms` | Histogram | — |

## Traces

Every request creates a span tree:

```
http.POST /api/chat          (AspNetCore)
  └ ai.chat                  (custom ActivitySource)
      └ ai.prompt_sent       (event: hash, truncated)
      └ http.POST /v1/...    (HttpClient instrumentation)
      └ ai.response_received (event: length, finish_reason)
    CorrelationId            (tag on every span)
```

All spans carry `ai.provider`, `ai.model`, `ai.cost`, `ai.total_tokens`, `http.correlation_id`.

## Prompt Logging

PII is masked before it touches disk:

| Pattern | Before | After |
|---------|--------|-------|
| Email | `john@example.com` | `***@***.***` |
| API Key | `sk-proj-abc...` | `[REDACTED:API_KEY]` |
| Phone | `555-123-4567` | `***-***-****` |
| SSN | `123-45-6789` | `***-**-****` |
| Credit Card | `4532-1234-5678-9010` | `****-****-****-****` |

Prompts longer than `Logging:MaxPromptLength` (default 500 chars) are truncated with `[TRUNCATED:orig=Nchars]`.

Full prompt content is **never** logged unless `LogFullPrompts: true` (off by default).

## Cost Tracking

Built-in pricing table for supported models in `appsettings.json`:

```json
{
  "CostTracking": {
    "ModelPricingPer1KTokens": {
      "gpt-4o": 0.0025,
      "claude-3-5-sonnet-20241022": 0.003,
      "gemini-2.0-flash": 0.0001,
      "llama3.2": 0
    }
  }
}
```

Cost is computed inline during `ChatAsync()` and recorded as both a metric (`ai_cost_total`) and a span tag.

## Alerts

Rules defined in `Dashboards/alerts.yml`:

| Alert | Condition | Severity |
|-------|-----------|----------|
| GPTHighLatency | OpenAI p95 > 5s for 5m | Warning |
| HighErrorRate | Error rate > 10% for 5m | Critical |
| OpenAIUnavailable | 90% failure rate for 2m | Critical |
| OllamaOffline | Health check fails | Warning |
| TokenUsageDoubles | Rate doubles vs trailing hour | Warning |
| CostSpike | Hourly cost exceeds $50 | Critical |
| EmbeddingApiDown | Traffic continues but embeddings stop | Critical |

## Retry Visibility

Every retry is tracked:

- **Metric:** `ai_provider_retries_total{provider="OpenAI"}`
- **Tag:** `ai.retry_count` on the activity span
- **Log:** Structured event with retry count and duration
- **Fallback provider** logged when primary fails

Exponential backoff: `100ms × 2^attempt` with jitter via Polly.

## Dashboards

### AI Overview
Requests, latency P95, cost, error rate — 4 stat panels + time series.

### Token Usage
Tokens by provider, model, prompt vs completion breakdown.

### Cost Dashboard
Today / month / per-request cost, daily trends, cost by model and endpoint.

### Provider Comparison
Success rate, avg latency, retries, fallbacks — side by side.

All dashboards are auto-provisioned via Grafana file provisioning.

## Quick Start

```bash
# 1. Clone
git clone <repo>
cd AspNetCoreAIObservability

# 2. Set API keys
export OPENAI_API_KEY=sk-...
export ANTHROPIC_API_KEY=sk-ant-...
export GOOGLE_API_KEY=AIza...

# 3. Start
cd Docker
docker compose up -d

# 4. Verify
curl http://localhost:8080/health
curl http://localhost:3000  # Grafana (admin/admin)
curl http://localhost:8081  # Seq

# 5. Send a test
curl -X POST http://localhost:8080/api/chat \
  -H "Content-Type: application/json" \
  -H "X-Correlation-Id: demo-001" \
  -d '{"prompt":"What is the capital of France?","userId":"test"}'
```

## Configuration

All settings via environment variables with prefix `AI_OBSERVABILITY_`:

| Variable | Default | Description |
|----------|---------|-------------|
| `AI_OBSERVABILITY_AiProviders__OpenAI__ApiKey` | — | OpenAI key |
| `AI_OBSERVABILITY_Telemetry__OtlpEndpoint` | `http://otel-collector:4317` | OTLP gRPC |
| `AI_OBSERVABILITY_Seq__Url` | `http://seq:5341` | Seq sink |
| `AI_OBSERVABILITY_Logging__MaxPromptLength` | `500` | Truncation limit |
| `AI_OBSERVABILITY_Telemetry__Sampling__Probability` | `1.0` | Trace ratio |

## Production Guidance

- **Sampling:** Set `Sampling.Probability` to 0.1–0.5 for high throughput. Use head-based `TraceIdRatioBasedSampler`.
- **Scalability:** Stateless API — scale horizontally behind a load balancer. Prometheus scrapes each instance.
- **Resilience:** Polly retry policies with exponential backoff. Circuit breakers for model endpoints.
- **Security:** API keys in env vars or Key Vault. PII masking enforced before prompt logs. No secrets in appsettings.
- **Cost:** Budget alerts at $50/h. Pricing table in config for accurate cost tracking.
- **Multi-tenancy:** Add `tenant_id` tag to all metrics/spans. Isolate dashboards by folder/org in Grafana.

## License

MIT

---

Built by [Dheer Gupta](https://dheergupta.in) — AI Observability, Production Diagnostics & Platform Engineering.
