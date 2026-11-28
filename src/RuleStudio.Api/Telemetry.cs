using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using RuleStudio.Application.Validation;

namespace RuleStudio.Api;

/// <summary>OpenTelemetry traces and metrics.</summary>
internal static partial class Telemetry
{
    private const string EndpointSetting = "OTEL_EXPORTER_OTLP_ENDPOINT";

    private const string ServiceName = "rule-studio";

    // These configure an exporter but do not turn export on by themselves.
    private static readonly string[] SignalEndpointSettings =
        ["OTEL_EXPORTER_OTLP_TRACES_ENDPOINT", "OTEL_EXPORTER_OTLP_METRICS_ENDPOINT"];

    // Fine around the 300 ms target of a validation, in milliseconds.
    private static readonly double[] ValidationBuckets =
        [5, 10, 25, 50, 75, 100, 150, 200, 300, 400, 500, 1000, 2500, 5000, 10000];

    /// <summary>
    /// Warns when a signal's endpoint is set without the general one, so that missing telemetry is not a surprise.
    /// Only names are logged: an endpoint can hold credentials.
    /// </summary>
    public static void WarnAboutIgnoredEndpoints(ILogger logger, IConfiguration configuration)
    {
        if (!string.IsNullOrWhiteSpace(configuration[EndpointSetting]))
        {
            return;
        }

        foreach (var setting in SignalEndpointSettings.Where(name => !string.IsNullOrWhiteSpace(configuration[name])))
        {
            LogIgnoredEndpoint(logger, setting, EndpointSetting);
        }
    }

    /// <summary>
    /// Collects traces and metrics. They are exported only when an OTLP endpoint is configured: without one the
    /// service exports nothing.
    /// </summary>
    public static IServiceCollection AddTelemetry(this IServiceCollection services, IConfiguration configuration)
    {
        var export = !string.IsNullOrWhiteSpace(configuration[EndpointSetting]);

        services.AddOpenTelemetry()
            .ConfigureResource(resource =>
            {
                if (string.IsNullOrWhiteSpace(configuration["OTEL_SERVICE_NAME"]))
                {
                    resource.AddService(ServiceName);
                }
            })
            .WithTracing(tracing =>
            {
                // Exceptions are not recorded on spans: their messages can quote request data.
                tracing.AddAspNetCoreInstrumentation(options =>
                {
                    options.RecordException = false;
                    options.Filter = context => !context.Request.Path.StartsWithSegments("/health");
                });

                // The calls to the engine and the database, from the sources .NET and Npgsql have themselves. Neither
                // records a body or a parameter value. The processor has to be added before the exporter.
                tracing.AddSource("System.Net.Http", "Npgsql").AddProcessor(new WithoutExceptionMessages());
                if (export)
                {
                    tracing.AddOtlpExporter();
                }
            })
            .WithMetrics(metrics =>
            {
                metrics.AddMeter(ValidationMetrics.MeterName)
                    .AddView(
                        "studio.validation.duration",
                        new ExplicitBucketHistogramConfiguration { Boundaries = ValidationBuckets });
                if (export)
                {
                    metrics.AddOtlpExporter();
                }
            });

        return services;
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "{Setting} is set but nothing is exported: export is turned on only by {Required}")]
    private static partial void LogIgnoredEndpoint(ILogger logger, string setting, string required);
}
