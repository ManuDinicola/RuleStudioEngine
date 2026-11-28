using System.Diagnostics.Metrics;
using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using RuleStudio.Api.Tests.Conditions;
using RuleStudio.Api.Tests.Persistence;
using RuleStudio.Domain;
using RuleStudio.Infrastructure.Engine;
using static RuleStudio.Api.Tests.Publishing.PublishHost;
using static RuleStudio.Api.Tests.RuleSets.RuleSetHost;
using static RuleStudio.Api.Tests.Validation.CheckFixtures;

namespace RuleStudio.Api.Tests.Publishing;

/// <summary>Publishing a draft (SPEC 2 section 8): what is written, and every reason to write nothing.</summary>
public sealed class PublishTests(StudioDatabaseServer server)
{
    private static readonly Dictionary<string, string> FourEyes = new() { ["RuleStudio:RequireFourEyes"] = "true" };

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Publishing_stores_the_version_removes_the_draft_and_audits_it()
    {
        await using var host = await PublishHost.CreateAsync(server);
        using var editor = await host.EditorAsync();
        using var publisher = await host.PublisherAsync();
        var etag = await PublishableAsync(editor, Single() with { EvaluationMode = EvaluationModes.Full });

        using var response = await PublishAsync(publisher, etag, $"  {Comment}  ");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(VersionPath(1), response.Headers.Location?.ToString());
        Assert.Equal(1, (await response.ReadJsonAsync()).GetProperty("version").GetInt32());
        await using var context = host.Database.CreateContext();
        var stored = Assert.Single(context.Versions);
        Assert.Equal(RuleSetVersionStatus.Published, stored.Status);
        Assert.Equal("pat", stored.PublishedBy);
        Assert.Equal(Comment, stored.Comment);
        Assert.Equal("loan-application", stored.ContextSchema);
        Assert.Equal(EvaluationModes.Full, stored.EvaluationMode);
        Assert.True(JsonElement.DeepEquals(
            Entities.Json("""{ "id": "n-1", "kind": "rule", "rule": "loan.has-guarantor" }"""), stored.Expression));
        Assert.Equal(2, stored.Graph.Nodes.Count);
        Assert.Equal(0, await host.CountAsync("rule_set_draft"));
        var audit = Assert.Single(await host.AuditAsync(AuditAction.Published));
        Assert.Equal(
            ("pat", AuditEntityType.RuleSet, Set, 1),
            (audit.Actor, audit.EntityType, audit.EntityId, audit.EntityVersion!.Value));
        Assert.Null(audit.Details);
    }

    [Fact]
    public async Task Conditions_are_inlined_at_their_pinned_versions()
    {
        await using var host = await PublishHost.CreateAsync(server);
        using var editor = await host.EditorAsync();
        using var publisher = await host.PublisherAsync();
        await ConditionHost.CreateConditionAsync(editor);
        using var newer = await SendAsync(
            editor, HttpMethod.Post, $"{ConditionHost.One}/versions", ConditionHost.NewVersion());
        var etag = await PublishableAsync(editor, ConditionHost.Using((ConditionHost.Adult, 1)) with
        {
            Edges = [new("e1", "n-0", "decision", null)],
        });

        // A newer version is only a warning, which does not stop a publish.
        using var response = await PublishAsync(publisher, etag);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        await using var context = host.Database.CreateContext();
        var condition = Assert.Single(context.Versions).Expression.GetProperty("condition");
        Assert.Equal(1, condition.GetProperty("version").GetInt32());
        Assert.Equal(18, condition.GetProperty("clauses")[0].GetProperty("value").GetInt32());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abcd")]
    [InlineData("   ab    ")]
    [InlineData("a long comment with \u0000 in it")]
    public async Task A_comment_of_fewer_than_5_characters_or_with_bad_text_is_400(string? comment)
    {
        await using var host = await PublishHost.CreateAsync(server);
        using var editor = await host.EditorAsync();
        using var publisher = await host.PublisherAsync();
        var etag = await PublishableAsync(editor);

        using var response = await PublishAsync(publisher, etag, comment);

        await AssertNothingPublishedAsync(host, response, HttpStatusCode.BadRequest, "request-invalid");
    }

    [Theory]
    [InlineData("""{ "draftEtag": "\"1\"", "comment": "bad \ud800 text" }""")]
    [InlineData("""{ "draftEtag": 1, "comment": "Ready for production" }""")]
    [InlineData("""{ "comment": "Ready for production" }""")]
    [InlineData("null")]
    [InlineData("{ nope")]
    public async Task A_hostile_publish_body_is_400(string body)
    {
        await using var host = await PublishHost.CreateAsync(server);
        using var publisher = await host.PublisherAsync();

        using var response = await SendAsync(publisher, HttpMethod.Post, PublishPath, body);

        await AssertNothingPublishedAsync(host, response, HttpStatusCode.BadRequest, "request-invalid");
    }

    [Fact]
    public async Task A_comment_that_is_too_long_is_400_and_one_of_5_characters_is_enough()
    {
        await using var host = await PublishHost.CreateAsync(server);
        using var editor = await host.EditorAsync();
        using var publisher = await host.PublisherAsync();
        var etag = await PublishableAsync(editor);

        using var tooLong = await PublishAsync(publisher, etag, new string('a', 2001));
        await AssertNothingPublishedAsync(host, tooLong, HttpStatusCode.BadRequest, "request-invalid");
        using var five = await PublishAsync(publisher, etag, "abcde");

        Assert.Equal(HttpStatusCode.Created, five.StatusCode);
    }

    [Fact]
    public async Task A_stale_draft_tag_is_409_before_anything_is_checked()
    {
        await using var host = await PublishHost.CreateAsync(server);
        using var editor = await host.EditorAsync();
        using var publisher = await host.PublisherAsync();
        var stale = await PublishableAsync(editor);
        await SaveAsync(editor, Single("applicant.is-blacklisted"));
        host.EngineRequests.Clear();

        using var response = await PublishAsync(publisher, stale);

        await AssertNothingPublishedAsync(host, response, HttpStatusCode.Conflict, "draft-conflict");
        Assert.Empty(host.EngineRequests);
    }

    [Fact]
    public async Task Without_a_stored_draft_there_is_nothing_to_publish()
    {
        await using var host = await PublishHost.CreateAsync(server);
        using var editor = await host.EditorAsync();
        using var publisher = await host.PublisherAsync();
        var etag = await PublishableAsync(editor);
        using var discard = await SendAsync(editor, HttpMethod.Delete, DraftPath);

        using var old = await PublishAsync(publisher, etag);
        using var fresh = await PublishAsync(publisher, "\"new\"");

        await AssertNothingPublishedAsync(host, old, HttpStatusCode.Conflict, "draft-conflict");
        await AssertNothingPublishedAsync(host, fresh, HttpStatusCode.Conflict, "draft-conflict");
    }

    [Fact]
    public async Task A_rule_set_that_does_not_exist_is_404()
    {
        await using var host = await PublishHost.CreateAsync(server, empty: true);
        using var publisher = await host.PublisherAsync();

        using var response = await PublishAsync(publisher, "\"1\"");

        await AssertNothingPublishedAsync(host, response, HttpStatusCode.NotFound, "not-found");
    }

    [Theory]
    [InlineData("loan.has-guarantor", "n-lost", "node-detached")]
    [InlineData("no.such-rule", null, "rule-unknown")]
    public async Task A_graph_with_an_error_is_422_with_the_problems(string rule, string? detached, string code)
    {
        await using var host = await PublishHost.CreateAsync(server);
        using var editor = await host.EditorAsync();
        using var publisher = await host.PublisherAsync();
        var graph = Single(rule);
        if (detached is not null)
        {
            graph = graph with
            {
                Nodes = [.. graph.Nodes, new(detached, GraphNodeTypes.CodeRule, new(0, 0), null, null, rule, null)],
            };
        }

        var etag = await PublishableAsync(editor, graph);

        using var response = await PublishAsync(publisher, etag);

        var body = await AssertNothingPublishedAsync(
            host, response, HttpStatusCode.UnprocessableEntity, "graph-invalid");
        Assert.Contains(
            body.GetProperty("problems").EnumerateArray(),
            problem => problem.GetProperty("code").GetString() == code);
    }

    [Fact]
    public async Task A_failing_test_case_is_422_with_the_results()
    {
        await using var host = await PublishHost.CreateAsync(server);
        using var editor = await host.EditorAsync();
        using var publisher = await host.PublisherAsync();
        var etag = await PublishableAsync(editor);
        await CreateCaseAsync(editor, "wrong", Guaranteed, expected: false);

        using var response = await PublishAsync(publisher, etag);

        var body = await AssertNothingPublishedAsync(
            host, response, HttpStatusCode.UnprocessableEntity, "tests-failed");
        var results = body.GetProperty("results").EnumerateArray()
            .Select(result => $"{result.GetProperty("name").GetString()}/{result.GetProperty("passed").GetBoolean()}");
        Assert.Equal(["guaranteed/True", "wrong/False"], results);
    }

    [Fact]
    public async Task A_test_case_without_a_decision_fails_the_publish()
    {
        await using var host = await PublishHost.CreateAsync(server);
        using var editor = await host.EditorAsync();
        using var publisher = await host.PublisherAsync();
        var etag = await PublishableAsync(editor);
        await CreateCaseAsync(editor, "incomplete", """{ "amount": "many" }""");

        using var response = await PublishAsync(publisher, etag);

        await AssertNothingPublishedAsync(host, response, HttpStatusCode.UnprocessableEntity, "tests-failed");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_test_case_is_required_unless_the_setting_says_otherwise(bool required)
    {
        await using var host = await PublishHost.CreateAsync(
            server,
            settings: required
                ? null
                : new Dictionary<string, string> { ["RuleStudio:RequireTestCasesToPublish"] = "false" });
        using var editor = await host.EditorAsync();
        using var publisher = await host.PublisherAsync();
        var etag = await SaveAsync(editor, Single());

        using var response = await PublishAsync(publisher, etag);

        if (required)
        {
            await AssertNothingPublishedAsync(host, response, HttpStatusCode.UnprocessableEntity, "tests-required");
        }
        else
        {
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }
    }

    [Theory]
    [InlineData("pat")]
    [InlineData("PAT")]
    public async Task With_four_eyes_the_last_editor_cannot_publish(string editorName)
    {
        await using var host = await PublishHost.CreateAsync(server, settings: FourEyes);
        using var author = await host.PublisherAsync(editorName);
        using var publisher = await host.PublisherAsync("pat");
        var etag = await PublishableAsync(author);

        using var refused = await PublishAsync(publisher, etag);
        await AssertNothingPublishedAsync(host, refused, HttpStatusCode.Forbidden, "four-eyes-required");
        using var other = await host.PublisherAsync("paul");
        using var accepted = await PublishAsync(other, etag);

        Assert.Equal(HttpStatusCode.Created, accepted.StatusCode);
    }

    [Fact]
    public async Task Without_four_eyes_the_last_editor_publishes()
    {
        await using var host = await PublishHost.CreateAsync(server);
        using var publisher = await host.PublisherAsync();

        using var response = await PublishAsync(publisher, await PublishableAsync(publisher));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task The_checks_come_in_the_order_of_the_specification()
    {
        await using var host = await PublishHost.CreateAsync(server, settings: FourEyes);
        using var publisher = await host.PublisherAsync();

        // All by the last editor: graph errors come before the tests, and the tests before four eyes.
        using var graph = await PublishAsync(publisher, await SaveAsync(publisher, Single("no.such-rule")));
        await AssertNothingPublishedAsync(host, graph, HttpStatusCode.UnprocessableEntity, "graph-invalid");
        using var noTests = await PublishAsync(publisher, await SaveAsync(publisher, Single()));
        await AssertNothingPublishedAsync(host, noTests, HttpStatusCode.UnprocessableEntity, "tests-required");
        await CreateCaseAsync(publisher, "wrong", Guaranteed, expected: false);
        using var failed = await PublishAsync(publisher, await SaveAsync(publisher, Single()));
        await AssertNothingPublishedAsync(host, failed, HttpStatusCode.UnprocessableEntity, "tests-failed");
    }

    // Review Focus 3.
    [Theory]
    [InlineData("/api/v1/rulesets/validate")]
    [InlineData("/api/v1/evaluations")]
    public async Task With_the_engine_down_nothing_is_published(string failingPath)
    {
        var down = false;
        await using var host = await PublishHost.CreateAsync(server, services => services
            .AddHttpClient(EngineHttp.ClientName)
            .AddHttpMessageHandler(() => new Outage(path => down && path == failingPath)));
        using var editor = await host.EditorAsync();
        using var publisher = await host.PublisherAsync();
        var etag = await PublishableAsync(editor);
        down = true;

        using var response = await PublishAsync(publisher, etag);

        await AssertNothingPublishedAsync(host, response, HttpStatusCode.BadGateway, "engine-unavailable");
        Assert.Equal(etag, (await GetDraftAsync(editor, Set)).ETag);
    }

    [Fact]
    public async Task The_engine_is_not_called_once_the_rule_set_is_locked()
    {
        var hook = new CommandHook();
        await using var host = await PublishHost.CreateAsync(server, Intercept(hook));
        using var editor = await host.EditorAsync();
        using var publisher = await host.PublisherAsync();
        var etag = await PublishableAsync(editor);
        var before = -1;
        hook.Arm("for update", () =>
        {
            before = host.EngineRequests.Count;
            return Task.CompletedTask;
        });

        using var response = await PublishAsync(publisher, etag);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.True(before > 0);
        Assert.Equal(before, host.EngineRequests.Count);
    }

    [Fact]
    public async Task Listeners_are_notified_only_when_the_publish_commits()
    {
        await using var host = await PublishHost.CreateAsync(server);
        using var editor = await host.EditorAsync();
        using var publisher = await host.PublisherAsync();
        var etag = await PublishableAsync(editor);
        await using var listener = new NpgsqlConnection(host.Database.ConnectionString(StudioDatabase.Engine));
        var received = new List<string>();
        listener.Notification += (_, notification) => received.Add($"{notification.Channel}:{notification.Payload}");
        await listener.OpenAsync(Ct);
        await using (var listen = new NpgsqlCommand("listen rules_changed", listener))
        {
            await listen.ExecuteNonQueryAsync(Ct);
        }

        // A write of the transaction fails: nothing of it may remain, and nobody may hear of it.
        await host.Database.ExecuteAsAdminAsync(
            "alter table rules.audit_event add constraint no_publish check (action <> 'Published') not valid");
        using var failed = await PublishAsync(publisher, etag);

        await AssertNothingPublishedAsync(host, failed, HttpStatusCode.InternalServerError, "internal-error");
        Assert.Equal(etag, (await GetDraftAsync(editor, Set)).ETag);
        Assert.False(await listener.WaitAsync(500, Ct));
        await host.Database.ExecuteAsAdminAsync("alter table rules.audit_event drop constraint no_publish");

        using var response = await PublishAsync(publisher, etag);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.True(await listener.WaitAsync(5000, Ct));
        Assert.Equal([$"rules_changed:{Set}"], received);
    }

    [Fact]
    public async Task Publishes_and_rejections_are_counted_with_their_reason()
    {
        await using var host = await PublishHost.CreateAsync(server);
        using var editor = await host.EditorAsync();
        using var publisher = await host.PublisherAsync();
        var etag = await PublishableAsync(editor);
        var factory = host.Api.Services.GetRequiredService<IMeterFactory>();
        var counted = new List<string>();
        using var meters = new MeterListener
        {
            InstrumentPublished = (instrument, listener) =>
            {
                if (instrument.Name.StartsWith("studio.publish", StringComparison.Ordinal)
                    && instrument.Meter.Name == "RuleStudio" && ReferenceEquals(instrument.Meter.Scope, factory))
                {
                    listener.EnableMeasurementEvents(instrument);
                }
            },
        };
        meters.SetMeasurementEventCallback<long>((instrument, value, tags, _) => counted.Add(
            $"{instrument.Name} {value} {string.Join(',', tags.ToArray().Select(tag => $"{tag.Key}={tag.Value}"))}"));
        meters.Start();

        using var invalid = await PublishAsync(publisher, etag, "no");
        using var stale = await PublishAsync(publisher, "\"1\"");
        using var published = await PublishAsync(publisher, etag);

        Assert.Equal(
            [
                "studio.publish.rejections 1 reason=request-invalid",
                "studio.publish.rejections 1 reason=draft-conflict",
                "studio.publishes 1 ",
            ],
            counted);
    }

    [Fact]
    public async Task Test_contexts_reach_no_log_and_no_audit_event()
    {
        const string secret = "Zq7SecretMarker";
        var logs = new CapturingLoggerProvider();
        await using var host = await PublishHost.CreateAsync(server, services => services.AddLogging(logging =>
        {
            logging.AddProvider(logs);
            logging.AddFilter<CapturingLoggerProvider>(null, LogLevel.Trace);
        }));
        using var editor = await host.EditorAsync();
        using var publisher = await host.PublisherAsync();
        var etag = await SaveAsync(editor, Single());
        var context = Guaranteed.Replace("FR", secret, StringComparison.Ordinal);
        var id = await CreateCaseAsync(editor, "secret", context, expected: false);

        using var failed = await PublishAsync(publisher, etag);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, failed.StatusCode);
        using var fixedCase = await SendAsync(editor, HttpMethod.Put, $"{Cases}/{id}", Case("secret", context));
        Assert.Equal(HttpStatusCode.OK, fixedCase.StatusCode);
        await host.Database.ExecuteAsAdminAsync(
            "alter table rules.audit_event add constraint no_publish check (action <> 'Published') not valid");
        using var broken = await PublishAsync(publisher, etag);
        Assert.Equal(HttpStatusCode.InternalServerError, broken.StatusCode);
        await host.Database.ExecuteAsAdminAsync("alter table rules.audit_event drop constraint no_publish");
        using var published = await PublishAsync(publisher, etag);
        Assert.Equal(HttpStatusCode.Created, published.StatusCode);

        Assert.Contains(logs.Entries, entry => entry.Contains("Unexpected error:", StringComparison.Ordinal)
            && entry.Contains("Npgsql.PostgresException", StringComparison.Ordinal));
        Assert.DoesNotContain(logs.Entries, entry => entry.Contains(secret, StringComparison.Ordinal));
        Assert.DoesNotContain(
            await host.Database.QueryAsync("select details::text from rules.audit_event"),
            details => details.Contains(secret, StringComparison.Ordinal));
    }

    private static async Task<JsonElement> AssertNothingPublishedAsync(
        PublishHost host, HttpResponseMessage response, HttpStatusCode status, string type)
    {
        var body = await AssertProblemAsync(response, status, type);
        Assert.Empty(await host.VersionsAsync());
        Assert.Empty(await host.AuditAsync(AuditAction.Published));
        return body;
    }

    private sealed class Outage(Func<string, bool> fails) : DelegatingHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken) =>
            fails(request.RequestUri!.AbsolutePath)
                ? throw new HttpRequestException("down")
                : base.SendAsync(request, cancellationToken);
    }
}
