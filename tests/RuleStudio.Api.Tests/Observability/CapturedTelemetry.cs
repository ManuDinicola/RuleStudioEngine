using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace RuleStudio.Api.Tests.Observability;

/// <summary>
/// Collects, as text, what Studio's OpenTelemetry pipeline would export. Activity sources are shared by every host in
/// the process (the in-memory engine too), so a test may see more spans than its own.
/// </summary>
internal sealed class CapturedTelemetry
{
    private readonly ConcurrentQueue<string> _spans = new();
    private readonly ConcurrentQueue<string> _metrics = new();

    /// <summary>Each exported span: source, name, kind, status, tags and events.</summary>
    public IReadOnlyList<string> Spans => [.. _spans];

    /// <summary>Each exported metric point: meter, name and tags.</summary>
    public IReadOnlyList<string> Metrics => [.. _metrics];

    public void Attach(IServiceCollection services)
    {
        services.ConfigureOpenTelemetryTracerProvider(tracing => tracing.AddProcessor(new Spy(_spans)));
        services.ConfigureOpenTelemetryMeterProvider(
            metrics => metrics.AddReader(new BaseExportingMetricReader(new MetricSpy(_metrics))));
    }

    private static string Join(IEnumerable<KeyValuePair<string, object?>> tags) => string.Join(
        ' ',
        tags.Select(tag => $"{tag.Key}={(tag.Value is string[] many ? string.Join(',', many) : tag.Value)}"));

    private sealed class Spy(ConcurrentQueue<string> spans) : BaseProcessor<Activity>
    {
        // As the exporting processors do: a span that is not recorded is not exported.
        public override void OnEnd(Activity data)
        {
            if (data.Recorded)
            {
                var events = data.Events.Select(item => $"{item.Name} {Join(item.Tags)}");
                spans.Enqueue(
                    $"[{data.Source.Name}] {data.DisplayName} {data.Kind} {data.Status} {data.StatusDescription} "
                    + $"{Join(data.TagObjects)} {string.Join(' ', events)}");
            }
        }
    }

    private sealed class MetricSpy(ConcurrentQueue<string> captured) : BaseExporter<Metric>
    {
        public override ExportResult Export(in Batch<Metric> batch)
        {
            foreach (var metric in batch)
            {
                foreach (ref readonly var point in metric.GetMetricPoints())
                {
                    var tags = new List<KeyValuePair<string, object?>>();
                    foreach (var tag in point.Tags)
                    {
                        tags.Add(tag);
                    }

                    captured.Enqueue($"{metric.MeterName} {metric.Name} {Join(tags)}");
                }
            }

            return ExportResult.Success;
        }
    }
}
