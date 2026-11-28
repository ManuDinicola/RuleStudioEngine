using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RuleStudio.Api.Tests.Persistence;
using RuleStudio.Domain;
using RuleStudio.Infrastructure.Persistence;
using static RuleStudio.Api.Tests.RuleSets.RuleSetHost;

namespace RuleStudio.Api.Tests.RuleSets;

public sealed class DraftEndpointTests(StudioDatabaseServer server)
{
    private const string Draft = $"{Sets}/loan/draft";

    private const int MaxBytes = 1024 * 1024;

    [Fact]
    public async Task Saving_with_the_current_etag_stores_the_graph_and_gives_a_new_etag()
    {
        await using var host = await CreateAsync();
        using var editor = await host.EditorAsync("fred");
        var (_, first) = await GetDraftAsync(editor, "loan");

        using var response = await SendAsync(editor, HttpMethod.Put, Draft, Graph(), first);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var second = response.Headers.GetValues("ETag").Single();
        Assert.NotEqual(first, second);
        var saved = await response.ReadJsonAsync();
        var (read, etag) = await GetDraftAsync(editor, "loan");
        Assert.Equal(second, etag);
        Assert.Equal("fred", read.GetProperty("updatedBy").GetString());
        Assert.Equal(
            saved.GetProperty("updatedAt").GetDateTimeOffset(), read.GetProperty("updatedAt").GetDateTimeOffset());
        Assert.Equal(4, read.GetProperty("graph").GetProperty("nodes").GetArrayLength());

        var audit = (await host.AuditAsync())[^1];
        Assert.Equal(
            (AuditAction.DraftSaved, AuditEntityType.RuleSet, "loan", "fred"),
            (audit.Action, audit.EntityType, audit.EntityId, audit.Actor));
        Assert.Null(audit.Details);
    }

    [Fact]
    public async Task A_stale_etag_is_a_draft_conflict_and_changes_nothing()
    {
        await using var host = await CreateAsync();
        using var editor = await host.EditorAsync();
        var (_, first) = await GetDraftAsync(editor, "loan");
        using (var saved = await SendAsync(editor, HttpMethod.Put, Draft, Graph(), first))
        {
            Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        }

        foreach (var etag in new[] { first, "\"new\"", "\"new-0-0\"", "\"0\"", "*", "garbage" })
        {
            using var response = await SendAsync(editor, HttpMethod.Put, Draft, Graph(CanvasGraph.Empty(Schema)), etag);

            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Equal("draft-conflict", await response.ReadProblemTypeAsync());
        }

        var (read, _) = await GetDraftAsync(editor, "loan");
        Assert.Equal(4, read.GetProperty("graph").GetProperty("nodes").GetArrayLength());
        Assert.Equal(2, (await host.AuditAsync()).Count);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task Saving_without_If_Match_needs_the_precondition(string? ifMatch)
    {
        await using var host = await CreateAsync();
        using var editor = await host.EditorAsync();

        using var response = await SendAsync(editor, HttpMethod.Put, Draft, Graph(), ifMatch);

        Assert.Equal((HttpStatusCode)428, response.StatusCode);
        Assert.Equal("precondition-required", await response.ReadProblemTypeAsync());
        Assert.Single(await host.AuditAsync());
    }

    [Fact]
    public async Task Without_a_draft_or_a_version_the_draft_is_empty_and_new()
    {
        await using var host = await CreateAsync();
        using var editor = await host.EditorAsync();
        await DiscardAsync(editor);

        var (draft, etag) = await GetDraftAsync(editor, "loan");

        Assert.Equal("\"new-0-0\"", etag);
        Assert.False(draft.GetProperty("exists").GetBoolean());
        Assert.Equal(JsonValueKind.Null, draft.GetProperty("updatedAt").ValueKind);
        Assert.Equal(JsonValueKind.Null, draft.GetProperty("updatedBy").ValueKind);
        Assert.Equal(JsonValueKind.Null, draft.GetProperty("basedOnVersion").ValueKind);
        Assert.Equal(1, draft.GetProperty("graph").GetProperty("nodes").GetArrayLength());
    }

    [Fact]
    public async Task Editing_without_a_draft_starts_from_the_active_version()
    {
        await using var host = await CreateAsync();
        using var editor = await host.EditorAsync();
        await DiscardAsync(editor);
        await host.PublishAsync("loan", 1, graph: Entities.Graph());
        await host.PublishAsync("loan", 2, RuleSetVersionStatus.Retired, graph: CanvasGraph.Empty(Schema));

        var (draft, etag) = await GetDraftAsync(editor, "loan");

        Assert.Equal("\"new-2-1\"", etag);
        Assert.False(draft.GetProperty("exists").GetBoolean());
        Assert.Equal(1, draft.GetProperty("basedOnVersion").GetInt32());
        Assert.Equal(4, draft.GetProperty("graph").GetProperty("nodes").GetArrayLength());

        using var response = await SendAsync(editor, HttpMethod.Put, Draft, Graph(), etag);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var (stored, _) = await GetDraftAsync(editor, "loan");
        Assert.True(stored.GetProperty("exists").GetBoolean());
        Assert.Equal(1, stored.GetProperty("basedOnVersion").GetInt32());

        using var again = await SendAsync(editor, HttpMethod.Put, Draft, Graph(), etag);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal("draft-conflict", await again.ReadProblemTypeAsync());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Of_two_concurrent_saves_exactly_one_wins(bool creating)
    {
        var barrier = new SaveBarrier();
        await using var host = await CreateAsync(
            services => services.ConfigureDbContext<RuleStudioDbContext>(options => options.AddInterceptors(barrier)));
        using var ann = await host.EditorAsync("ann");
        using var bob = await host.EditorAsync("bob");
        if (creating)
        {
            await DiscardAsync(ann);
        }

        var (_, etag) = await GetDraftAsync(ann, "loan");
        var before = (await host.AuditAsync()).Count;

        // Both requests have read the same state before either writes, so only the database can tell them apart.
        barrier.Arm(2);
        var responses = await Task.WhenAll(
            SendAsync(ann, HttpMethod.Put, Draft, Graph(), etag),
            SendAsync(bob, HttpMethod.Put, Draft, Graph(CanvasGraph.Empty(Schema)), etag));

        Assert.Equal(
            [HttpStatusCode.OK, HttpStatusCode.Conflict],
            responses.Select(response => response.StatusCode).Order());
        var loser = responses.Single(response => response.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal("draft-conflict", await loser.ReadProblemTypeAsync());
        var audit = await host.AuditAsync();
        Assert.Equal(before + 1, audit.Count);
        var (draft, _) = await GetDraftAsync(ann, "loan");
        Assert.Equal(audit[^1].Actor, draft.GetProperty("updatedBy").GetString());
        foreach (var response in responses)
        {
            response.Dispose();
        }
    }

    [Fact]
    public async Task Discarding_removes_the_draft_and_audits_it()
    {
        await using var host = await CreateAsync();
        using var editor = await host.EditorAsync();

        await DiscardAsync(editor);

        var audit = (await host.AuditAsync())[^1];
        Assert.Equal((AuditAction.DraftDiscarded, "loan"), (audit.Action, audit.EntityId));
        using var again = await SendAsync(editor, HttpMethod.Delete, Draft);
        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);
        Assert.Equal(2, (await host.AuditAsync()).Count);
    }

    [Fact]
    public async Task Discarding_honours_an_If_Match_header()
    {
        await using var host = await CreateAsync();
        using var editor = await host.EditorAsync();

        using var response = await SendAsync(editor, HttpMethod.Delete, Draft, ifMatch: "\"1\"");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("draft-conflict", await response.ReadProblemTypeAsync());
        var (_, etag) = await GetDraftAsync(editor, "loan");
        using var current = await SendAsync(editor, HttpMethod.Delete, Draft, ifMatch: etag);
        Assert.Equal(HttpStatusCode.NoContent, current.StatusCode);
    }

    [Fact]
    public async Task An_archived_rule_set_can_be_read_but_its_draft_cannot_be_changed()
    {
        await using var host = await CreateAsync();
        using var editor = await host.EditorAsync();
        var (_, etag) = await GetDraftAsync(editor, "loan");
        await host.Database.ExecuteAsAdminAsync("update rules.rule_set set archived_at = now(), archived_by = 'a'");

        await GetDraftAsync(editor, "loan");
        using var save = await SendAsync(editor, HttpMethod.Put, Draft, Graph(), etag);
        using var discard = await SendAsync(editor, HttpMethod.Delete, Draft);

        Assert.Equal(HttpStatusCode.Conflict, save.StatusCode);
        Assert.Equal("conflict", await save.ReadProblemTypeAsync());
        Assert.Equal(HttpStatusCode.Conflict, discard.StatusCode);
    }

    [Fact]
    public async Task A_half_built_graph_with_structural_errors_saves()
    {
        await using var host = await CreateAsync();
        using var editor = await host.EditorAsync();
        var (_, etag) = await GetDraftAsync(editor, "loan");
        const string graph = """
            { "schemaVersion": 1, "contextSchema": "loan-application", "evaluationMode": "Full",
              "nodes": [ { "id": "decision", "type": "decision", "position": { "x": 1e300, "y": -5e-324 } },
                         { "id": "g", "type": "gate", "operator": "and", "position": { "x": 1, "y": 1 } },
                         { "id": "r", "type": "codeRule", "rule": "no.such", "position": { "x": 2, "y": 2 },
                           "parameters": { "big": 1e99, "small": 1.5e-90, "zero": 0.0, "text": "😀" } } ],
              "edges": [ { "id": "loop", "source": "g", "target": "g", "order": 10 } ] }
            """;

        using var response = await SendAsync(editor, HttpMethod.Put, Draft, graph, etag);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        // What the database gives back (jsonb writes numbers out in full) can be saved again.
        var (stored, next) = await GetDraftAsync(editor, "loan");
        using var again = await SendAsync(
            editor, HttpMethod.Put, Draft, stored.GetProperty("graph").GetRawText(), next);
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
    }

    // Cases are picked by name: xUnit cannot carry lone surrogates in theory data.
    [Theory]
    [InlineData("null")]
    [InlineData("array")]
    [InlineData("empty-object")]
    [InlineData("truncated")]
    [InlineData("empty")]
    [InlineData("number")]
    [InlineData("nodes-null")]
    [InlineData("node-null")]
    [InlineData("wrong-type")]
    [InlineData("huge-schema-version")]
    [InlineData("other-context")]
    [InlineData("unknown-type")]
    [InlineData("duplicate-id")]
    [InlineData("missing-target")]
    [InlineData("no-decision")]
    [InlineData("10000-nodes")]
    [InlineData("nul-rule")]
    [InlineData("surrogate-id")]
    [InlineData("surrogate-member")]
    [InlineData("nul-unknown-member")]
    [InlineData("nul-context")]
    [InlineData("huge-number")]
    [InlineData("tiny-number")]
    [InlineData("long-number")]
    [InlineData("huge-position")]
    [InlineData("deep-parameters")]
    [InlineData("very-deep")]
    [InlineData("invalid-utf8")]
    public async Task A_malformed_or_hostile_graph_is_refused(string name)
    {
        await using var host = await CreateAsync();
        using var editor = await host.EditorAsync();
        var (_, etag) = await GetDraftAsync(editor, "loan");

        using var response = await PutBytesAsync(editor, Hostile(name), etag);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("request-invalid", await response.ReadProblemTypeAsync());
        Assert.Single(await host.AuditAsync());
    }

    [Fact]
    public async Task Shape_errors_are_listed_in_the_problem()
    {
        await using var host = await CreateAsync();
        using var editor = await host.EditorAsync();

        using var response = await PutBytesAsync(editor, Hostile("huge-number"), "\"new\"");

        var problem = Assert.Single((await response.ReadJsonAsync()).GetProperty("problems").EnumerateArray());
        Assert.Equal("definition-invalid", problem.GetProperty("code").GetString());
        Assert.Equal("r", problem.GetProperty("nodeId").GetString());
        Assert.StartsWith("nodes[1].parameters:", problem.GetProperty("message").GetString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_body_over_1_MB_is_too_large(bool declaresLength)
    {
        await using var host = await CreateAsync();
        using var editor = await host.EditorAsync();
        var (_, etag) = await GetDraftAsync(editor, "loan");
        var graph = Graph();
        var body = Encoding.UTF8.GetBytes(graph + new string(' ', MaxBytes + 1 - graph.Length));

        foreach (var (method, path) in new[] { (HttpMethod.Put, Draft), (HttpMethod.Post, Sets) })
        {
            using var request = new HttpRequestMessage(method, new Uri(path, UriKind.Relative))
            {
                Content = declaresLength ? new ByteArrayContent(body) : new StreamContent(new UnknownLengthStream(body)),
            };
            request.Content.Headers.ContentType = new("application/json");
            request.Headers.TryAddWithoutValidation("If-Match", etag);

            using var response = await editor.SendAsync(request, TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
            Assert.Equal("payload-too-large", await response.ReadProblemTypeAsync());
        }

        using var allowed = await SendAsync(
            editor, HttpMethod.Put, Draft, graph + new string(' ', MaxBytes - graph.Length), etag);
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
    }

    private static async Task<HttpResponseMessage> PutBytesAsync(HttpClient client, byte[] body, string etag)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, new Uri(Draft, UriKind.Relative))
        {
            Content = new ByteArrayContent(body),
        };
        request.Content.Headers.ContentType = new("application/json");
        request.Headers.TryAddWithoutValidation("If-Match", etag);
        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private static byte[] Hostile(string name)
    {
        const string decision = """{ "id": "decision", "type": "decision", "position": { "x": 0, "y": 0 } }""";

        static string Doc(string nodes, string context = Schema, string version = "1", string edges = "") =>
            $$"""
            { "schemaVersion": {{version}}, "contextSchema": "{{context}}", "evaluationMode": "Full",
              "nodes": [ {{nodes}} ], "edges": [ {{edges}} ] }
            """;

        static string Rule(string parameters, string id = "r", string extra = "") =>
            $$"""
            { "id": "{{id}}", "type": "codeRule", "rule": "a", "position": { "x": 0, "y": 0 },
              "parameters": {{parameters}}{{extra}} }
            """;

        static string With(string node) => Doc($"{decision}, {node}");

        var text = name switch
        {
            "null" => "null",
            "array" => "[]",
            "empty-object" => "{}",
            "truncated" => "{",
            "empty" => "",
            "number" => "5",
            "nodes-null" => Doc(decision).Replace("\"nodes\": [", "\"nodes\": null, \"x\": [", StringComparison.Ordinal),
            "node-null" => With("null"),
            "wrong-type" => With("""{ "id": 7 }"""),
            "huge-schema-version" => Doc(decision, version: "1e400"),
            "other-context" => Doc(decision, context: "other"),
            "unknown-type" => With("""{ "id": "x", "type": "magic", "position": { "x": 0, "y": 0 } }"""),
            "duplicate-id" => Doc($"{decision}, {decision}"),
            "missing-target" => Doc(decision, edges: """{ "id": "e", "source": "decision", "target": "x" }"""),
            "no-decision" => Doc(""),
            "10000-nodes" => Doc(string.Join(',', Enumerable.Range(0, 10_000).Select(i => $$"""{"id":"n{{i}}"}"""))),
            "nul-rule" => With("""{ "id": "r", "type": "codeRule", "rule": "a\u0000", "position": { "x": 0, "y": 0 } }"""),
            "surrogate-id" => With(Rule("{}", @"\ud800")),
            "surrogate-member" => With(Rule("{}", extra: """, "\udc00": 1""")),
            "nul-unknown-member" => With(Rule("{}", extra: """, "x": { "y": "\u0000" }""")),
            "nul-context" => Doc(decision, context: @"loan-application\u0000"),
            "huge-number" => With(Rule("""{ "n": 1e200000 }""")),
            "tiny-number" => With(Rule("""{ "n": [ 1e-200000 ] }""")),
            "long-number" => With(Rule($$"""{ "n": {{new string('9', 200_000)}} }""")),
            "huge-position" => With(
                """{ "id": "r", "type": "codeRule", "rule": "a", "position": { "x": 1e400, "y": 0 } }"""),
            "deep-parameters" => With(Rule("{\"a\":" + new string('[', 33) + new string(']', 33) + "}")),
            "very-deep" => With(Rule("{\"a\":" + new string('[', 5000) + new string(']', 5000) + "}")),
            "invalid-utf8" => With(Rule("""{ "s": "~" }""")),
            _ => throw new ArgumentOutOfRangeException(nameof(name), name, null),
        };
        var bytes = Encoding.UTF8.GetBytes(text);
        if (name == "invalid-utf8")
        {
            bytes[Array.IndexOf(bytes, (byte)'~')] = 0xFF;
        }

        return bytes;
    }

    private async Task<RuleSetHost> CreateAsync(Action<IServiceCollection>? configure = null)
    {
        var host = await RuleSetHost.CreateAsync(server, configure);
        using var editor = await host.EditorAsync();
        await CreateSetAsync(editor, "loan");
        return host;
    }

    private static async Task DiscardAsync(HttpClient editor)
    {
        using var response = await SendAsync(editor, HttpMethod.Delete, Draft);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }
}
