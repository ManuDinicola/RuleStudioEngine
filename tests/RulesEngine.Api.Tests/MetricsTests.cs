using System.Diagnostics.Metrics;
using System.Net;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Metrics;

namespace RulesEngine.Api.Tests;

public sealed class MetricsTests
{
    [Fact]
    public async Task A_decision_is_counted_and_timed_with_its_tags()
    {
        using var api = new TestApi();
        using var recorded = new Recorded(api);

        await api.PostAsync(Requests.Evaluations, Requests.Spec);

        var count = Assert.Single(recorded.Of("rules.evaluations"));
        Assert.Equal(1, count.Value);
        Assert.Equal(["decision=True", "ruleset=loan-eligibility", "version=3"], count.Tags);
        var duration = Assert.Single(recorded.Of("rules.evaluation.duration"));
        Assert.Equal(["ruleset=loan-eligibility"], duration.Tags);
        Assert.True(duration.Value > 0);
        Assert.Equal("ms", duration.Unit);
    }

    [Fact]
    public async Task An_inline_decision_is_tagged_as_inline()
    {
        using var api = new TestApi();
        using var recorded = new Recorded(api);

        await api.PostAsync(Requests.Evaluations, Requests.Inline(Requests.Guarantor));

        Assert.Equal(
            ["decision=True", "ruleset=(inline)", "version=(inline)"],
            Assert.Single(recorded.Of("rules.evaluations")).Tags);
        Assert.Equal(["ruleset=(inline)"], Assert.Single(recorded.Of("rules.evaluation.duration")).Tags);
    }

    [Theory]
    [InlineData("""{ "ruleSetId": "unknown", "context": {} }""")]
    [InlineData("""{ "ruleSetId": "loan-eligibility", "context": {} }""")]
    [InlineData("""{ "contextSchema": "loan-application", "expression": { "kind": "nand" }, "context": {} }""")]
    [InlineData("{")]
    public async Task A_request_without_a_decision_is_not_counted_or_timed(string body)
    {
        using var api = new TestApi();
        using var recorded = new Recorded(api);

        await api.PostAsync(Requests.Evaluations, body);

        Assert.Empty(recorded.Of("rules.evaluations"));
        Assert.Empty(recorded.Of("rules.evaluation.duration"));
    }

    [Fact]
    public async Task A_failed_rule_is_counted_as_an_error_only()
    {
        using var api = new TestApi();
        using var recorded = new Recorded(api);
        api.Rules.Replacements["loan.has-guarantor"] = _ => throw new InvalidOperationException();

        var response = await api.PostAsync(Requests.Evaluations, Requests.Spec);

        Assert.Equal(HttpStatusCode.InternalServerError, response.Status);
        Assert.Equal(["rule=loan.has-guarantor"], Assert.Single(recorded.Of("rules.errors")).Tags);
        Assert.Empty(recorded.Of("rules.evaluations"));
        Assert.Empty(recorded.Of("rules.evaluation.duration"));
    }

    [Fact]
    public async Task The_telemetry_pipeline_collects_the_meter_with_buckets_that_show_a_5_ms_target()
    {
        var telemetry = new CapturedTelemetry();
        using var factory = new TestApi();
        using var observed = factory.WithWebHostBuilder(builder => telemetry.Attach(builder));
        using var client = observed.CreateClient();
        using var content = new StringContent(Requests.Spec, System.Text.Encoding.UTF8, "application/json");

        using var response = await client.PostAsync(
            new Uri(Requests.Evaluations, UriKind.Relative), content, TestContext.Current.CancellationToken);
        observed.Services.GetRequiredService<MeterProvider>().ForceFlush();

        var ours = telemetry.Metrics.Where(metric => metric.Meter == "RulesEngine").ToList();
        Assert.Contains(ours, metric => metric.Name == "rules.evaluations");
        var duration = ours.First(metric => metric.Name == "rules.evaluation.duration");
        Assert.Equal(
            [0.05, 0.1, 0.25, 0.5, 1, 2, 3, 4, 5, 7.5, 10, 25, 50, 100, 500, double.PositiveInfinity],
            duration.HistogramBounds.Distinct());
    }

    private sealed record Measurement(string Instrument, double Value, string[] Tags, string? Unit);

    /// <summary>Records every measurement of one service's meter.</summary>
    private sealed class Recorded : IDisposable
    {
        private readonly MeterListener _listener = new();
        private readonly System.Collections.Concurrent.ConcurrentQueue<Measurement> _measurements = new();

        public Recorded(TestApi api)
        {
            api.StartClient().Dispose();
            var factory = api.Services.GetRequiredService<IMeterFactory>();
            _listener.InstrumentPublished = (instrument, listener) =>
            {
                if (ReferenceEquals(instrument.Meter.Scope, factory) && instrument.Meter.Name == "RulesEngine")
                {
                    listener.EnableMeasurementEvents(instrument);
                }
            };
            _listener.SetMeasurementEventCallback<long>(
                (instrument, value, tags, _) => Record(instrument, value, tags));
            _listener.SetMeasurementEventCallback<double>(
                (instrument, value, tags, _) => Record(instrument, value, tags));
            _listener.Start();
        }

        public IReadOnlyList<Measurement> Of(string instrument) =>
            [.. _measurements.Where(measurement => measurement.Instrument == instrument)];

        public void Dispose() => _listener.Dispose();

        private void Record(Instrument instrument, double value, ReadOnlySpan<KeyValuePair<string, object?>> tags) =>
            _measurements.Enqueue(new Measurement(
                instrument.Name,
                value,
                [.. tags.ToArray().Select(tag => $"{tag.Key}={tag.Value}").Order(StringComparer.Ordinal)],
                instrument.Unit));
    }
}
