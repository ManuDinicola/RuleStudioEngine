using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;
using RulesEngine.Domain;

namespace RulesEngine.Api.Tests;

public sealed class TracingTests
{
    [Fact]
    public async Task The_server_span_continues_the_callers_trace_and_carries_the_evaluation_id()
    {
        var telemetry = new CapturedTelemetry();
        using var factory = new TestApi();
        using var observed = factory.WithWebHostBuilder(builder => telemetry.Attach(builder));
        var traceId = ActivityTraceId.CreateRandom();

        var response = await SendAsync(observed, HttpMethod.Post, Requests.Evaluations, traceId, Requests.Spec);

        var span = await SpanOfAsync(telemetry, traceId);
        Assert.Equal(ActivityKind.Server, span.Kind);
        Assert.Equal(
            JsonElement.Parse(response).GetProperty("evaluationId").GetGuid(),
            span.GetTagItem("rules.evaluation.id"));
    }

    [Theory]
    [InlineData("/health/live")]
    [InlineData("/health/ready")]
    public async Task Health_probes_are_not_traced(string path)
    {
        var telemetry = new CapturedTelemetry();
        using var factory = new TestApi();
        using var observed = factory.WithWebHostBuilder(builder => telemetry.Attach(builder));
        var probe = ActivityTraceId.CreateRandom();
        var other = ActivityTraceId.CreateRandom();

        await SendAsync(observed, HttpMethod.Get, path, probe);
        await SendAsync(observed, HttpMethod.Get, "/api/v1/rules", other);

        await SpanOfAsync(telemetry, other);
        Assert.DoesNotContain(telemetry.Spans, span => span.TraceId == probe);
    }

    [Fact]
    public async Task Spans_and_metric_tags_hold_no_personal_data()
    {
        const string Personal = """
            { "applicant": { "age": 30, "countryCode": "SECRETLAND" }, "amount": 987654321 }
            """;
        var telemetry = new CapturedTelemetry();
        using var factory = new TestApi();
        factory.Rules.Replacements["loan.has-guarantor"] =
            _ => throw new InvalidOperationException("SECRET-MESSAGE about SECRETLAND");
        using var observed = factory.WithWebHostBuilder(builder => telemetry.Attach(builder));
        var failing = ActivityTraceId.CreateRandom();
        var invalid = ActivityTraceId.CreateRandom();
        var unexpected = ActivityTraceId.CreateRandom();

        await SendAsync(observed, HttpMethod.Post, Requests.Evaluations, failing, Requests.ForRuleSet(Personal));
        await SendAsync(
            observed,
            HttpMethod.Post,
            Requests.Evaluations,
            invalid,
            Requests.ForRuleSet("""{ "applicant": { "age": "SECRET-AGE" } }"""));
        factory.Rules.FailLookups = new InvalidOperationException("SECRET-MESSAGE unexpected");
        await SendAsync(observed, HttpMethod.Post, Requests.Evaluations, unexpected, Requests.ForRuleSet(Personal));
        observed.Services.GetRequiredService<MeterProvider>().ForceFlush();

        foreach (var traceId in new[] { failing, invalid, unexpected })
        {
            var span = await SpanOfAsync(telemetry, traceId);
            var text = string.Join(
                '\n',
                span.TagObjects.Select(tag => $"{tag.Key}={tag.Value}")
                    .Concat(span.Events.SelectMany(item => item.Tags.Select(tag => $"{item.Name}:{tag.Key}={tag.Value}")))
                    .Append(span.DisplayName)
                    .Append(span.StatusDescription ?? ""));
            AssertClean(text);
        }

        AssertClean(string.Join('\n', telemetry.Metrics.Where(m => m.Meter == "RulesEngine").SelectMany(m => m.Tags)));
    }

    [Fact]
    public async Task Without_an_endpoint_nothing_is_sent_even_to_the_default_collector()
    {
        using var ipv4 = TryListen(IPAddress.Loopback, 4317);
        using var ipv6 = TryListen(IPAddress.IPv6Loopback, 4317);
        Assert.SkipWhen(ipv4 is null || ipv6 is null, "Port 4317 is in use on this machine.");
        using var api = ShortExportIntervals(new TestApi());

        await api.PostAsync(Requests.Evaluations, Requests.Spec);
        await Task.Delay(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);

        Assert.False(ipv4.Server.Poll(0, SelectMode.SelectRead));
        Assert.False(ipv6.Server.Poll(0, SelectMode.SelectRead));
    }

    [Fact]
    public async Task With_an_endpoint_telemetry_is_sent_to_it()
    {
        using var collector = TryListen(IPAddress.Loopback, 0)!;
        var port = ((IPEndPoint)collector.LocalEndpoint).Port;
        using var api = ShortExportIntervals(new TestApi())
            .WithHostSetting("OTEL_EXPORTER_OTLP_ENDPOINT", $"http://127.0.0.1:{port}");

        await api.PostAsync(Requests.Evaluations, Requests.Spec);

        using var connection = await collector.AcceptTcpClientAsync(TestContext.Current.CancellationToken)
            .AsTask()
            .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.True(connection.Connected);
    }

    [Fact]
    public async Task An_unreachable_collector_does_not_get_in_the_way()
    {
        var elapsed = Stopwatch.StartNew();
        using (var api = ShortExportIntervals(new TestApi())
            .WithHostSetting("OTEL_EXPORTER_OTLP_ENDPOINT", "http://127.0.0.1:1"))
        {
            var response = await api.PostAsync(Requests.Evaluations, Requests.Spec);
            Assert.Equal(HttpStatusCode.OK, response.Status);
            await Task.Delay(500, TestContext.Current.CancellationToken);
        }

        Assert.True(elapsed.Elapsed < TimeSpan.FromSeconds(20), $"Took {elapsed.Elapsed}.");
    }

    private static TestApi ShortExportIntervals(TestApi api) =>
        api.WithHostSetting("OTEL_BSP_SCHEDULE_DELAY", "100").WithHostSetting("OTEL_METRIC_EXPORT_INTERVAL", "200");

    private static TcpListener? TryListen(IPAddress address, int port)
    {
        var listener = new TcpListener(address, port);
        try
        {
            listener.Start();
            return listener;
        }
        catch (SocketException)
        {
            listener.Dispose();
            return null;
        }
    }

    private static async Task<string> SendAsync(
        WebApplicationFactory<Program> api, HttpMethod method, string path, ActivityTraceId traceId, string? body = null)
    {
        using var client = api.CreateClient();
        using var request = new HttpRequestMessage(method, new Uri(path, UriKind.Relative));
        request.Headers.Add("traceparent", $"00-{traceId}-{ActivitySpanId.CreateRandom()}-01");
        if (body is not null)
        {
            request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        }

        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        return await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
    }

    // A span ends just after the response has been sent.
    private static async Task<Activity> SpanOfAsync(CapturedTelemetry telemetry, ActivityTraceId traceId)
    {
        var elapsed = Stopwatch.StartNew();
        while (true)
        {
            if (telemetry.Spans.FirstOrDefault(span => span.TraceId == traceId) is { } span)
            {
                return span;
            }

            Assert.True(elapsed.Elapsed < TimeSpan.FromSeconds(5), "No span was collected for the request.");
            await Task.Delay(20, TestContext.Current.CancellationToken);
        }
    }

    private static void AssertClean(string text)
    {
        foreach (var value in new[] { "SECRET", "987654321", "is not in [", "is below" })
        {
            Assert.DoesNotContain(value, text, StringComparison.Ordinal);
        }
    }
}
