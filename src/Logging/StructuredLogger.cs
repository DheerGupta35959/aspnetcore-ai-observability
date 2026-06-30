using Serilog;
using Serilog.Events;

namespace AspNetCoreAIObservability.Logging;

public static class StructuredLogger
{
    public static void Configure(IConfiguration configuration)
    {
        var seqUrl = configuration["Seq:Url"] ?? "http://localhost:5341";

        Log.Logger = new LoggerConfiguration()
            .ReadFrom.Configuration(configuration)
            .Enrich.FromLogContext()
            .Enrich.WithMachineName()
            .Enrich.WithEnvironmentName()
            .Enrich.WithProperty("Application", "AspNetCoreAIObservability")
            .MinimumLevel.Information()
            .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
            .MinimumLevel.Override("System", LogEventLevel.Warning)
            .MinimumLevel.Override("Microsoft.AspNetCore.Diagnostics.HealthChecks", LogEventLevel.Error)
            .WriteTo.Console(outputTemplate:
                "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj} {Properties:j}{NewLine}{Exception}")
            .WriteTo.Seq(seqUrl)
            .CreateLogger();
    }

    public static Serilog.ILogger ForContext<T>() where T : class
        => Log.ForContext<T>();

    public static void StructuredInfo(string template, params object[] args)
        => Log.Information(template, args);

    public static void StructuredError(Exception ex, string template, params object[] args)
        => Log.Error(ex, template, args);

    public static void StructuredWarning(string template, params object[] args)
        => Log.Warning(template, args);

    public static IDisposable PushProperty(string name, object value)
        => Serilog.Context.LogContext.PushProperty(name, value);
}