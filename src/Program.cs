using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Serilog;
using AspNetCoreAIObservability.Configuration;
using AspNetCoreAIObservability.Logging;
using AspNetCoreAIObservability.Telemetry;
using AspNetCoreAIObservability.Metrics;
using AspNetCoreAIObservability.Middleware;
using AspNetCoreAIObservability.HealthChecks;

namespace AspNetCoreAIObservability;

public class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.Configuration.AddEnvironmentVariables("AI_OBSERVABILITY_");

        builder.Services.Configure<TelemetryOptions>(builder.Configuration.GetSection(TelemetryOptions.SectionName));
        builder.Services.Configure<AiProviderOptions>(builder.Configuration.GetSection(AiProviderOptions.SectionName));
        builder.Services.Configure<LoggingOptions>(builder.Configuration.GetSection(LoggingOptions.SectionName));
        builder.Services.Configure<CostOptions>(builder.Configuration.GetSection(CostOptions.SectionName));

        var telemetryOptions = builder.Configuration.GetSection(TelemetryOptions.SectionName).Get<TelemetryOptions>() ?? new();

        StructuredLogger.Configure(builder.Configuration);
        builder.Host.UseSerilog();

        builder.Services.AddSingleton<Logging.IPromptLogger, Logging.PromptLogger>();
        builder.Services.AddSingleton<Services.ITokenMetricsService, Services.TokenMetricsService>();
        builder.Services.AddSingleton<Services.ICostTrackingService, Services.CostTrackingService>();
        builder.Services.AddSingleton<Services.IProviderMetricsService, Services.ProviderMetricsService>();

        builder.Services.AddHttpClient<Services.IAiService, Services.AiService>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(60);
            client.BaseAddress = new Uri("https://api.openai.com");
        });

        builder.Services.AddHealthChecks()
            .AddCheck<OpenAIHealthCheck>("openai", tags: new[] { "ai", "provider" })
            .AddCheck<RedisHealthCheck>("redis", tags: new[] { "cache" })
            .AddCheck<PostgreSqlHealthCheck>("postgres", tags: new[] { "db" });

        builder.Services.AddOpenTelemetry()
            .WithTracing(tracing =>
            {
                tracing.SetResourceBuilder(ResourceBuilder.CreateDefault()
                        .AddService(telemetryOptions.ServiceName, serviceVersion: telemetryOptions.ServiceVersion)
                        .AddAttributes(new[] { new KeyValuePair<string, object>("deployment.environment", builder.Environment.EnvironmentName) }))
                    .AddSource(TelemetryActivitySource.Instance.Name)
                    .AddAspNetCoreInstrumentation(o => o.RecordException = true)
                    .AddHttpClientInstrumentation()
                    .SetSampler(new TraceIdRatioBasedSampler(telemetryOptions.Sampling.Probability));

                if (telemetryOptions.EnableConsoleExporter)
                    tracing.AddConsoleExporter();

                if (telemetryOptions.EnableOtlpExporter && !string.IsNullOrEmpty(telemetryOptions.OtlpEndpoint))
                    tracing.AddOtlpExporter(o => o.Endpoint = new Uri(telemetryOptions.OtlpEndpoint));
            })
            .WithMetrics(metrics =>
            {
                metrics.SetResourceBuilder(ResourceBuilder.CreateDefault()
                        .AddService(telemetryOptions.ServiceName, serviceVersion: telemetryOptions.ServiceVersion))
                    .AddMeter(TokenMetrics.MeterName)
                    .AddMeter(CostMetrics.MeterName)
                    .AddMeter(LatencyMetrics.MeterName)
                    .AddMeter(ProviderMetrics.MeterName)
                    .AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation()
                    .AddRuntimeInstrumentation()
                    .AddPrometheusExporter(opts => opts.ScrapeEndpointPath = "/metrics");
            });

        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSwaggerGen(c =>
        {
            c.SwaggerDoc("v1", new() { Title = "AI Observability API", Version = "v1" });
            c.OperationFilter<SwaggerCorrelationIdOperationFilter>();
        });

        var app = builder.Build();

        app.UseCorrelationId();
        app.UseRequestLogging();
        app.UseSerilogRequestLogging();

        if (app.Environment.IsDevelopment())
        {
            app.UseSwagger();
            app.UseSwaggerUI(c =>
            {
                c.SwaggerEndpoint("/swagger/v1/swagger.json", "AI Observability v1");
                c.RoutePrefix = "swagger";
            });
        }

        app.MapControllers();
        app.MapHealthChecks("/health");
        app.MapHealthChecks("/health/ready", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
        {
            Predicate = check => check.Tags.Contains("ready"),
        });
        app.MapHealthChecks("/health/live", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
        {
            Predicate = _ => false,
        });

        app.Run();
    }
}