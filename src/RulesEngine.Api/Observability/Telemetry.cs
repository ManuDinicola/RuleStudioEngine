using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using RulesEngine.Api.Evaluations;

namespace RulesEngine.Api.Observability;

/// <summary>OpenTelemetry traces and metrics.</summary>
internal static partial class Telemetry
{
    private const string EndpointSetting = "OTEL_EXPORTER_OTLP_ENDPOINT";

    private const string ServiceName = "rules-engine";

    // These configure an exporter but do not turn export on by themselves.
    private static readonly string[] SignalEndpointSettings =
        ["OTEL_EXPORTER_OTLP_TRACES_ENDPOINT", "OTEL_EXPORTER_OTLP_METRICS_ENDPOINT"];

    // The default buckets are far too coarse to show a 5 ms target.
    private static readonly double[] DurationBuckets =
        [0.05, 0.1, 0.25, 0.5, 1, 2, 3, 4, 5, 7.5, 10, 25, 50, 100, 500];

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
    /// service makes no outbound call.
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
                if (export)
                {
                    tracing.AddOtlpExporter();
                }
            })
            .WithMetrics(metrics =>
            {
                metrics.AddMeter(EvaluationMetrics.MeterName)
                    .AddView(
                        EvaluationMetrics.DurationName,
                        new ExplicitBucketHistogramConfiguration { Boundaries = DurationBuckets });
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
