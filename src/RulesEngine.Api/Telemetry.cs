using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace RulesEngine.Api;

/// <summary>OpenTelemetry traces and metrics.</summary>
internal static class Telemetry
{
    private const string EndpointSetting = "OTEL_EXPORTER_OTLP_ENDPOINT";

    private const string ServiceName = "rules-engine";

    // The default buckets are far too coarse to show a 5 ms target.
    private static readonly double[] DurationBuckets =
        [0.05, 0.1, 0.25, 0.5, 1, 2, 3, 4, 5, 7.5, 10, 25, 50, 100, 500];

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
}
