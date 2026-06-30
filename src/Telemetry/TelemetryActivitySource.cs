using System.Diagnostics;

namespace AspNetCoreAIObservability.Telemetry;

public static class TelemetryActivitySource
{
    public static readonly ActivitySource Instance = new(TelemetryTags.ServiceName, TelemetryTags.ServiceVersion);

    public static Activity? StartAiActivity(string operation, string provider, string model)
    {
        var activity = Instance.StartActivity($"ai.{operation}", ActivityKind.Client);
        activity?.SetTag(TelemetryTags.Ai.Provider, provider);
        activity?.SetTag(TelemetryTags.Ai.Model, model);
        activity?.SetTag(TelemetryTags.Ai.Operation, operation);
        return activity;
    }

    public static Activity? StartDbActivity(string operation, string system)
    {
        var activity = Instance.StartActivity($"db.{operation}", ActivityKind.Internal);
        activity?.SetTag("db.system", system);
        activity?.SetTag("db.operation", operation);
        return activity;
    }

    public static Activity? StartHttpActivity(string method, string url)
    {
        var activity = Instance.StartActivity($"http.{method}", ActivityKind.Client);
        activity?.SetTag("http.method", method);
        activity?.SetTag("http.url", url);
        return activity;
    }
}