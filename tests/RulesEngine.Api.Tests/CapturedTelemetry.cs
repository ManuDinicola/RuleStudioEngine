using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace RulesEngine.Api.Tests;

/// <summary>
/// Collects what the service's OpenTelemetry pipeline would export. The ASP.NET Core activity source is shared by
/// every test service in the process, so tests select spans by their own trace id.
/// </summary>
internal sealed class CapturedTelemetry
{
    private readonly ConcurrentQueue<Activity> _spans = new();
    private readonly ConcurrentQueue<CapturedMetric> _metrics = new();

    public IReadOnlyList<Activity> Spans => [.. _spans];

    public IReadOnlyList<CapturedMetric> Metrics => [.. _metrics];

    public IWebHostBuilder Attach(IWebHostBuilder builder) => builder.ConfigureTestServices(services =>
    {
        services.ConfigureOpenTelemetryTracerProvider(tracing => tracing.AddProcessor(new Spy(_spans)));
        services.ConfigureOpenTelemetryMeterProvider(
            metrics => metrics.AddReader(new BaseExportingMetricReader(new MetricSpy(_metrics))));
    });

    private sealed class Spy(ConcurrentQueue<Activity> spans) : BaseProcessor<Activity>
    {
        public override void OnEnd(Activity data) => spans.Enqueue(data);
    }

    private sealed class MetricSpy(ConcurrentQueue<CapturedMetric> captured) : BaseExporter<Metric>
    {
        public override ExportResult Export(in Batch<Metric> batch)
        {
            foreach (var metric in batch)
            {
                var bounds = new List<double>();
                var tags = new List<string>();
                foreach (ref readonly var point in metric.GetMetricPoints())
                {
                    foreach (var tag in point.Tags)
                    {
                        tags.Add($"{tag.Key}={tag.Value}");
                    }

                    if (metric.MetricType == MetricType.Histogram)
                    {
                        foreach (var bucket in point.GetHistogramBuckets())
                        {
                            bounds.Add(bucket.ExplicitBound);
                        }
                    }
                }

                captured.Enqueue(new CapturedMetric(metric.MeterName, metric.Name, tags, bounds));
            }

            return ExportResult.Success;
        }
    }
}
