using System.Net;
using RuleStudio.Api.Tests.Persistence;
using RuleStudio.Domain;
using static RuleStudio.Api.Tests.Conditions.ConditionHost;
using static RuleStudio.Api.Tests.RuleSets.RuleSetHost;
using static RuleStudio.Api.Tests.Validation.CheckFixtures;

namespace RuleStudio.Api.Tests.TestCases;

public sealed class TestCaseTests(StudioDatabaseServer server)
{
    [Fact]
    public async Task A_test_case_is_created_listed_updated_and_deleted_with_an_audit_trail()
    {
        await using var host = await HostAsync(server);
        using var editor = await host.EditorAsync();

        using var created = await SendAsync(editor, HttpMethod.Post, Cases, Case("  Second  "));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var second = await created.ReadJsonAsync();
        var id = second.GetProperty("id").GetString()!;
        Assert.Equal('7', id[14]);
        Assert.Equal("Second", second.GetProperty("name").GetString());
        Assert.Equal(34, second.GetProperty("context").GetProperty("applicant").GetProperty("age").GetInt32());
        Assert.True(second.GetProperty("expectedDecision").GetBoolean());
        Assert.Equal("eve", second.GetProperty("updatedBy").GetString());
        await CreateCaseAsync(editor, "First", expected: false);

        var list = await GetAsync(editor, Cases);
        Assert.Equal(["First", "Second"], list.EnumerateArray().Select(c => c.GetProperty("name").GetString()));
        Assert.Equal(second.GetProperty("updatedAt").GetString(), list[1].GetProperty("updatedAt").GetString());

        using var bob = await host.EditorAsync("bob");
        using var updated = await SendAsync(
            bob, HttpMethod.Put, $"{Cases}/{id}", Case("Renamed", """{ "amount": 2.50 }""", false));
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        var renamed = await updated.ReadJsonAsync();
        Assert.Equal(id, renamed.GetProperty("id").GetString());
        Assert.Equal("bob", renamed.GetProperty("updatedBy").GetString());
        Assert.False(renamed.GetProperty("expectedDecision").GetBoolean());
        var stored = (await GetAsync(editor, Cases))[1];
        Assert.Equal("Renamed", stored.GetProperty("name").GetString());
        Assert.Equal("2.50", stored.GetProperty("context").GetProperty("amount").GetRawText());

        using var deleted = await SendAsync(editor, HttpMethod.Delete, $"{Cases}/{id}");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(1, (await GetAsync(editor, Cases)).GetArrayLength());

        var audit = (await host.AuditAsync()).Where(e => e.EntityType == AuditEntityType.TestCase).ToList();
        Assert.Equal(
            [
                AuditAction.TestCaseCreated, AuditAction.TestCaseCreated, AuditAction.TestCaseUpdated,
                AuditAction.TestCaseDeleted,
            ],
            audit.Select(e => e.Action));
        Assert.Equal(["eve", "eve", "bob", "eve"], audit.Select(e => e.Actor));
        Assert.Equal(id, audit[0].EntityId);
        Assert.All(audit, e =>
        {
            var only = Assert.Single(e.Details!.Value.EnumerateObject());
            Assert.Equal("ruleSetId", only.Name);
            Assert.Equal("loan", only.Value.GetString());
        });
    }

    [Fact]
    public async Task A_name_is_unique_within_a_rule_set_only()
    {
        await using var host = await HostAsync(server);
        using var editor = await host.EditorAsync();
        await host.AddRuleSetAsync("other", null);
        await CreateCaseAsync(editor, "one");
        var two = await CreateCaseAsync(editor, "two");

        using var again = await SendAsync(editor, HttpMethod.Post, Cases, Case("one"));
        using var rename = await SendAsync(editor, HttpMethod.Put, $"{Cases}/{two}", Case("one"));
        using var elsewhere = await SendAsync(
            editor, HttpMethod.Post, "/api/v1/rule-sets/other/test-cases", Case("one"));

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal("conflict", await again.ReadProblemTypeAsync());
        Assert.Equal(HttpStatusCode.Conflict, rename.StatusCode);
        Assert.Equal(HttpStatusCode.Created, elsewhere.StatusCode);
        Assert.Equal(3, (await host.AuditAsync()).Count(e => e.EntityType == AuditEntityType.TestCase));
    }

    [Fact]
    public async Task What_does_not_exist_is_404()
    {
        await using var host = await HostAsync(server);
        using var editor = await host.EditorAsync();
        await host.AddRuleSetAsync("other", null);
        var id = await CreateCaseAsync(editor, "one");
        var calls = new (HttpMethod Method, string Path)[]
        {
            (HttpMethod.Get, "/api/v1/rule-sets/none/test-cases"),
            (HttpMethod.Post, "/api/v1/rule-sets/none/test-cases"),
            (HttpMethod.Post, "/api/v1/rule-sets/none/test-cases/run"),
            (HttpMethod.Put, $"{Cases}/not-a-guid"),
            (HttpMethod.Put, $"{Cases}/{Guid.CreateVersion7()}"),
            (HttpMethod.Delete, $"{Cases}/{Guid.CreateVersion7()}"),
            (HttpMethod.Put, $"/api/v1/rule-sets/other/test-cases/{id}"),
            (HttpMethod.Delete, $"/api/v1/rule-sets/other/test-cases/{id}"),
        };

        foreach (var (method, path) in calls)
        {
            var body = method == HttpMethod.Put || method == HttpMethod.Post ? Case("x") : null;
            using var response = await SendAsync(editor, method, path, body);
            Assert.True(response.StatusCode == HttpStatusCode.NotFound, $"{method} {path}: {response.StatusCode}");
        }
    }

    [Fact]
    public async Task An_archived_rule_set_takes_no_new_test_case()
    {
        await using var host = await HostAsync(server);
        using var editor = await host.EditorAsync();
        await host.AddRuleSetAsync("old", null, archived: true);
        const string old = "/api/v1/rule-sets/old/test-cases";

        using var created = await SendAsync(editor, HttpMethod.Post, old, Case("x"));
        using var listed = await editor.GetPathAsync(old);

        Assert.Equal(HttpStatusCode.Conflict, created.StatusCode);
        Assert.Equal(HttpStatusCode.OK, listed.StatusCode);
    }

    // Chosen by name: xUnit would not keep a lone surrogate in theory data.
    public static TheoryData<string> Hostile => new(
        "no body", "unreadable", "null", "no name", "blank name", "long name", "nul in name", "no context",
        "null context", "array context", "string context", "huge number", "tiny number", "nul in context",
        "surrogate in context name", "duplicate member", "deep context", "no expected", "null expected",
        "text expected", "number expected");

    private static string Body(string name) => name switch
    {
        "no body" => "",
        "unreadable" => "{ nope",
        "null" => "null",
        "no name" => """{ "context": {}, "expectedDecision": true }""",
        "blank name" => Case("   "),
        "long name" => Case(new string('a', 201)),
        "nul in name" => """{ "name": "a\u0000", "context": {}, "expectedDecision": true }""",
        "no context" => """{ "name": "x", "expectedDecision": true }""",
        "null context" => Case("x", "null"),
        "array context" => Case("x", "[]"),
        "string context" => Case("x", "\"{}\""),
        "huge number" => Case("x", """{ "a": [ 1e200000 ] }"""),
        "tiny number" => Case("x", """{ "a": 1e-200000 }"""),
        "nul in context" => Case("x", """{ "a": { "b": "\u0000" } }"""),
        "surrogate in context name" => Case("x", """{ "\ud800": 1 }"""),
        "duplicate member" => Case("x", """{ "a": 1, "a": 2 }"""),
        "deep context" => Case(
            "x", string.Concat(Enumerable.Repeat("""{ "a": """, 40)) + "1" + new string('}', 40)),
        "no expected" => """{ "name": "x", "context": {} }""",
        "null expected" => """{ "name": "x", "context": {}, "expectedDecision": null }""",
        "text expected" => """{ "name": "x", "context": {}, "expectedDecision": "true" }""",
        "number expected" => """{ "name": "x", "context": {}, "expectedDecision": 1 }""",
        _ => throw new ArgumentOutOfRangeException(nameof(name)),
    };

    [Theory]
    [MemberData(nameof(Hostile))]
    public async Task A_hostile_test_case_is_400_and_stores_nothing(string kind)
    {
        await using var host = await HostAsync(server);
        using var editor = await host.EditorAsync();
        var id = await CreateCaseAsync(editor, "kept");

        using var created = await SendAsync(editor, HttpMethod.Post, Cases, Body(kind));
        using var updated = await SendAsync(editor, HttpMethod.Put, $"{Cases}/{id}", Body(kind));

        Assert.Equal(HttpStatusCode.BadRequest, created.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, updated.StatusCode);
        Assert.Equal("request-invalid", await created.ReadProblemTypeAsync());
        var list = await GetAsync(editor, Cases);
        Assert.Equal("kept", Assert.Single(list.EnumerateArray()).GetProperty("name").GetString());
    }

    [Fact]
    public async Task A_body_over_1_MB_is_413()
    {
        await using var host = await HostAsync(server);
        using var editor = await host.EditorAsync();

        using var response = await SendAsync(
            editor, HttpMethod.Post, Cases, Case("x", $$"""{ "a": "{{new string('a', 1024 * 1024)}}" }"""));

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }
}
