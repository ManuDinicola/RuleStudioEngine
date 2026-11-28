using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Console;
using Microsoft.Extensions.Options;
using OpenTelemetry.Metrics;
using RuleStudio.Api.Auth;
using RuleStudio.Api.Tests.Persistence;
using RuleStudio.Api.Tests.Publishing;
using static RuleStudio.Api.Tests.Publishing.PublishHost;
using static RuleStudio.Api.Tests.RuleSets.RuleSetHost;
using static RuleStudio.Api.Tests.Validation.CheckFixtures;

namespace RuleStudio.Api.Tests.Observability;

public sealed class TelemetryTests(StudioDatabaseServer server)
{
    private const string Secret = "Zq7SecretMarker";

    // The country is only text to the rules, so any value passes.
    private static readonly string SecretContext = Guaranteed.Replace("FR", Secret, StringComparison.Ordinal);

    [Fact]
    public async Task Studio_metrics_and_spans_are_exported_without_context_data()
    {
        var telemetry = new CapturedTelemetry();
        await using var host = await PublishHost.CreateAsync(server, telemetry.Attach);
        using var editor = await host.EditorAsync();
        using var publisher = await host.PublisherAsync();
        var etag = await SaveAsync(editor, Single());
        await CreateCaseAsync(editor, "guaranteed", SecretContext);

        await PostOkAsync(editor, Validate, Entities.Text(Single()));
        await PostOkAsync(editor, TestRun, TestRunBody(Single(), SecretContext));
        using var refused = await PublishAsync(publisher, etag, "no");
        using var published = await PublishAsync(publisher, etag);
        Assert.Equal(HttpStatusCode.Created, published.StatusCode);
        Assert.True(host.Api.Services.GetRequiredService<MeterProvider>().ForceFlush());

        var metrics = telemetry.Metrics;
        Assert.Contains("RuleStudio studio.publishes ", metrics);
        Assert.Contains("RuleStudio studio.publish.rejections reason=request-invalid", metrics);
        Assert.Contains("RuleStudio studio.validation.duration ", metrics);
        Assert.All(metrics, metric => Assert.StartsWith("RuleStudio ", metric, StringComparison.Ordinal));

        var spans = telemetry.Spans;
        Assert.Contains(spans, span => span.StartsWith("[Microsoft.AspNetCore]", StringComparison.Ordinal)
            && span.Contains("test-run", StringComparison.Ordinal));
        Assert.Contains(spans, span => span.StartsWith("[Npgsql]", StringComparison.Ordinal)
            && span.Contains("test_case", StringComparison.Ordinal));
        Assert.DoesNotContain(spans, span => span.Contains(Secret, StringComparison.OrdinalIgnoreCase));
    }

    // PostgreSQL's message can quote row values, and Npgsql puts the message of a failure on its span.
    [Fact]
    public async Task A_failed_database_command_puts_no_row_value_on_a_span()
    {
        var telemetry = new CapturedTelemetry();
        using var log = new CapturingLoggerProvider();
        await using var host = await PublishHost.CreateAsync(server, services =>
        {
            telemetry.Attach(services);
            services.AddLogging(logging => logging.AddProvider(log));
        });
        await host.Database.ExecuteAsAdminAsync("""
            create function rules.quote_row() returns trigger language plpgsql as
              $body$ begin raise exception 'refused %', 'Zq7' || 'SecretMarker'; end $body$;
            create trigger quote_row before insert on rules.audit_event
              for each row execute function rules.quote_row();
            """);
        using var editor = await host.EditorAsync();

        using var response = await SendAsync(editor, HttpMethod.Post, Cases, Case("quoted", SecretContext));

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var spans = telemetry.Spans;
        Assert.Contains(spans, span => span.StartsWith("[Npgsql]", StringComparison.Ordinal));
        Assert.DoesNotContain(spans, span => span.Contains(Secret, StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(log.Entries, entry => entry.Contains(Secret, StringComparison.OrdinalIgnoreCase));
    }

    // The test server's handler makes no span, so this call goes over a real socket, to a port nobody listens on.
    [Fact]
    public async Task A_call_to_the_engine_is_traced()
    {
        var telemetry = new CapturedTelemetry();
        await using var api = new StudioApi()
            .WithSetting("RuleStudio:Engine:BaseUrl", "https://127.0.0.1:1/")
            .WithSetting("RuleStudio:Engine:DevAuth", "true")
            .WithServices(telemetry.Attach);
        using var viewer = await api.CreateClientAsync("vic", StudioRoles.Viewer);

        using var response = await viewer.GetPathAsync("/api/v1/catalog/context-schemas");

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Contains(telemetry.Spans, span => span.StartsWith("[System.Net.Http]", StringComparison.Ordinal)
            && span.Contains("server.port=1 ", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Logs_are_json_and_sql_commands_are_not_logged_at_information()
    {
        using var log = new CapturingLoggerProvider();
        await using var host = await PublishHost.CreateAsync(
            server, services => services.AddLogging(logging => logging.AddProvider(log)));
        using var editor = await host.EditorAsync();
        await SaveAsync(editor, Single());

        var console = host.Api.Services.GetRequiredService<IOptionsMonitor<ConsoleLoggerOptions>>().CurrentValue;
        Assert.Equal(ConsoleFormatterNames.Json, console.FormatterName);
        Assert.NotEmpty(log.Entries);
        Assert.DoesNotContain(log.Entries, entry => entry.StartsWith(
            $"Microsoft.EntityFrameworkCore.Database.Command {LogLevel.Information}:", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_signal_endpoint_without_the_general_one_is_warned_about_by_name_only()
    {
        const string setting = "OTEL_EXPORTER_OTLP_TRACES_ENDPOINT";
        using var log = new CapturingLoggerProvider();
        await using var api = new StudioApi()
            .WithSetting(setting, $"http://user:{Secret}@127.0.0.1:1")
            .WithServices(services => services.AddLogging(logging => logging.AddProvider(log)));

        // The warning is written while the host starts.
        using var client = api.CreateAnonymousClient();

        var warning = Assert.Single(
            log.Entries, entry => entry.Contains("nothing is exported", StringComparison.Ordinal));
        Assert.Contains(setting, warning, StringComparison.Ordinal);
        Assert.DoesNotContain(Secret, warning, StringComparison.Ordinal);
    }
}
