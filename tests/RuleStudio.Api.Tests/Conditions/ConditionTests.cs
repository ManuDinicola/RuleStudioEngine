using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RuleStudio.Api.Tests.Engine;
using RuleStudio.Api.Tests.Persistence;
using RuleStudio.Domain;
using RuleStudio.Infrastructure.Engine;
using RuleStudio.Infrastructure.Persistence;
using static RuleStudio.Api.Tests.Conditions.ConditionHost;
using static RuleStudio.Api.Tests.RuleSets.RuleSetHost;

namespace RuleStudio.Api.Tests.Conditions;

public sealed class ConditionTests(StudioDatabaseServer server)
{
    private Task<ConditionHost> HostAsync() => ConditionHost.CreateAsync(server);

    [Fact]
    public async Task Creating_a_condition_stores_version_1_and_audits_it()
    {
        await using var host = await HostAsync();
        using var editor = await host.EditorAsync();

        using var response = await SendAsync(
            editor, HttpMethod.Post, ConditionHost.Conditions, NewCondition(name: " Adult "));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(One, response.Headers.Location?.OriginalString);
        Assert.Contains("/api/v1/rulesets/validate", host.EngineRequests);
        using var viewer = await host.ViewerAsync();
        var detail = await GetAsync(viewer, One);
        Assert.Equal(Adult, (await response.ReadJsonAsync()).GetProperty("id").GetString());
        Assert.Equal(Adult, detail.GetProperty("id").GetString());
        Assert.Equal("Adult", detail.GetProperty("name").GetString());
        Assert.Equal("Legal age", detail.GetProperty("description").GetString());
        Assert.Equal("loan-application", detail.GetProperty("contextSchema").GetString());
        Assert.Equal(1, detail.GetProperty("latestVersion").GetInt32());
        Assert.Equal("all", detail.GetProperty("match").GetString());
        Assert.Equal(18, detail.GetProperty("clauses")[0].GetProperty("value").GetInt32());
        Assert.Equal(0, detail.GetProperty("usedBy").GetInt32());
        Assert.False(detail.GetProperty("archived").GetBoolean());
        var version = Assert.Single(detail.GetProperty("versions").EnumerateArray());
        Assert.Equal(1, version.GetProperty("version").GetInt32());
        Assert.Equal("all", version.GetProperty("match").GetString());
        Assert.Equal("applicant.age", version.GetProperty("clauses")[0].GetProperty("field").GetString());
        Assert.Equal("eve", version.GetProperty("createdBy").GetString());
        Assert.Equal(JsonValueKind.Null, version.GetProperty("comment").ValueKind);
        Assert.Equal(JsonValueKind.String, version.GetProperty("createdAt").ValueKind);

        var audit = Assert.Single(await host.AuditAsync());
        Assert.Equal(
            (AuditAction.ConditionCreated, AuditEntityType.Condition, Adult, (int?)1, "eve"),
            (audit.Action, audit.EntityType, audit.EntityId, audit.EntityVersion, audit.Actor));
        Assert.Null(audit.Details);
    }

    [Theory]
    [InlineData("""[{ "field": "applicant.age", "operator": "gte", "value": "abc" }]""", "condition-value-invalid")]
    [InlineData("""[{ "field": "applicant.height", "operator": "gte", "value": 1 }]""", "condition-field-unknown")]
    [InlineData("""[{ "field": "applicant.age", "operator": "contains", "value": "a" }]""", "condition-operator-invalid")]
    [InlineData("""[{ "field": "applicant.age", "operator": "gte", "value": 1e99 }]""", "condition-value-invalid")]
    [InlineData("[]", "definition-invalid")]
    [InlineData("[1]", "definition-invalid")]
    public async Task A_definition_the_engine_rejects_is_not_saved(string clauses, string code)
    {
        await using var host = await HostAsync();
        using var editor = await host.EditorAsync();
        await CreateConditionAsync(editor, "other");

        using var created = await SendAsync(
            editor, HttpMethod.Post, ConditionHost.Conditions, NewCondition(clauses: clauses));
        using var versioned = await SendAsync(
            editor, HttpMethod.Post, $"{ConditionHost.Conditions}/other/versions", NewVersion(clauses: clauses));

        foreach (var response in new[] { created, versioned })
        {
            Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
            var body = await response.ReadJsonAsync();
            Assert.Equal("graph-invalid", body.GetProperty("type").GetString());
            var problem = body.GetProperty("problems")[0];
            Assert.Equal(code, problem.GetProperty("code").GetString());
            Assert.Equal("error", problem.GetProperty("severity").GetString());
            Assert.Equal(JsonValueKind.Null, problem.GetProperty("nodeId").ValueKind);
        }

        var item = Assert.Single((await GetAsync(editor, ConditionHost.Conditions)).EnumerateArray());
        Assert.Equal(1, item.GetProperty("latestVersion").GetInt32());
        Assert.Single(await host.AuditAsync());
    }

    [Fact]
    public async Task A_match_the_engine_does_not_know_is_rejected()
    {
        await using var host = await HostAsync();
        using var editor = await host.EditorAsync();

        using var response = await SendAsync(
            editor, HttpMethod.Post, ConditionHost.Conditions, NewCondition(match: "most"));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Empty(await host.AuditAsync());
    }

    [Fact]
    public async Task Without_the_engine_nothing_is_saved()
    {
        await using var host = await ConditionHost.CreateAsync(
            server,
            services => services.AddHttpClient(EngineHttp.ClientName).ConfigurePrimaryHttpMessageHandler(
                () => StubEngine.Answering(HttpStatusCode.ServiceUnavailable, "{}")));
        using var editor = await host.EditorAsync();

        using var response = await SendAsync(editor, HttpMethod.Post, ConditionHost.Conditions, NewCondition());

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Equal("engine-unavailable", await response.ReadProblemTypeAsync());
        Assert.Empty((await GetAsync(editor, ConditionHost.Conditions)).EnumerateArray());
        Assert.Empty(await host.AuditAsync());
    }

    [Theory]
    [InlineData(Adult)]
    [InlineData("applicant.country-in")] // a code rule
    public async Task An_id_that_is_taken_is_a_conflict(string id)
    {
        await using var host = await HostAsync();
        using var editor = await host.EditorAsync();
        await CreateConditionAsync(editor);

        using var response = await SendAsync(editor, HttpMethod.Post, ConditionHost.Conditions, NewCondition(id));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("conflict", await response.ReadProblemTypeAsync());
        Assert.Single(await host.AuditAsync());
    }

    [Fact]
    public async Task A_new_version_updates_the_header_and_keeps_the_old_version()
    {
        await using var host = await HostAsync();
        using var editor = await host.EditorAsync();
        await CreateConditionAsync(editor);
        using var second = await host.EditorAsync("sam");

        // The id and the context schema in the body are not read: they cannot change.
        var body = NewVersion("Grown up", comment: " Raised ", extra: """, "id": "x", "contextSchema": "nope" """);
        using var response = await SendAsync(second, HttpMethod.Post, $"{One}/versions", body);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(One, response.Headers.Location?.OriginalString);
        var detail = await GetAsync(editor, One);
        Assert.Equal("Grown up", detail.GetProperty("name").GetString());
        Assert.Equal(JsonValueKind.Null, detail.GetProperty("description").ValueKind);
        Assert.Equal("loan-application", detail.GetProperty("contextSchema").GetString());
        Assert.Equal(2, detail.GetProperty("latestVersion").GetInt32());
        Assert.Equal("any", detail.GetProperty("match").GetString());
        var versions = detail.GetProperty("versions").EnumerateArray().ToList();
        Assert.Equal([2, 1], versions.Select(v => v.GetProperty("version").GetInt32()));
        Assert.Equal("Raised", versions[0].GetProperty("comment").GetString());
        Assert.Equal("sam", versions[0].GetProperty("createdBy").GetString());
        Assert.Equal(21, versions[0].GetProperty("clauses")[0].GetProperty("value").GetInt32());
        Assert.Equal(18, versions[1].GetProperty("clauses")[0].GetProperty("value").GetInt32());
        var audit = (await host.AuditAsync())[^1];
        Assert.Equal(
            (AuditAction.ConditionVersionCreated, AuditEntityType.Condition, Adult, (int?)2, "sam"),
            (audit.Action, audit.EntityType, audit.EntityId, audit.EntityVersion, audit.Actor));
    }

    [Fact]
    public async Task Concurrent_new_versions_are_serialised()
    {
        var barrier = new LockBarrier();
        await using var host = await ConditionHost.CreateAsync(
            server,
            services => services.ConfigureDbContext<RuleStudioDbContext>(options => options.AddInterceptors(barrier)));
        using var editor = await host.EditorAsync();
        await CreateConditionAsync(editor);

        // All have passed the first checks before any of them takes the lock.
        barrier.Arm(4);
        var responses = await Task.WhenAll(Enumerable.Range(0, 4)
            .Select(_ => SendAsync(editor, HttpMethod.Post, $"{One}/versions", NewVersion())));

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.Created, response.StatusCode));
        var versions = (await GetAsync(editor, One)).GetProperty("versions").EnumerateArray();
        Assert.Equal([5, 4, 3, 2, 1], versions.Select(v => v.GetProperty("version").GetInt32()));
        foreach (var response in responses)
        {
            response.Dispose();
        }
    }

    [Fact]
    public async Task The_list_shows_the_latest_version_and_how_many_rule_sets_use_each_condition()
    {
        await using var host = await HostAsync();
        using var editor = await host.EditorAsync();
        await CreateConditionAsync(editor, "b", "Beta");
        await CreateConditionAsync(editor, "a", "Alpha");
        await CreateConditionAsync(editor, "c", "Gone");
        using (var version = await SendAsync(
            editor, HttpMethod.Post, $"{ConditionHost.Conditions}/a/versions", NewVersion("Alpha")))
        {
            Assert.Equal(HttpStatusCode.Created, version.StatusCode);
        }

        using (var archive = await SendAsync(editor, HttpMethod.Post, $"{ConditionHost.Conditions}/c/archive"))
        {
            Assert.Equal(HttpStatusCode.NoContent, archive.StatusCode);
        }

        // "one" has a draft and a version (counted once), "two" a version; the other two do not count.
        await host.AddRuleSetAsync("one", Using(("a", 1), ("a", 2)));
        await host.AddVersionAsync("one", 1, Using(("a", 1)));
        await host.AddRuleSetAsync("two", null);
        await host.AddVersionAsync("two", 1, Using(("a", 2)));
        await host.AddRuleSetAsync("retired", null);
        await host.AddVersionAsync("retired", 1, Using(("a", 1)), RuleSetVersionStatus.Retired);
        await host.AddRuleSetAsync("archived", Using(("a", 1)), archived: true);

        var items = (await GetAsync(editor, ConditionHost.Conditions)).EnumerateArray().ToList();
        var all = (await GetAsync(editor, $"{ConditionHost.Conditions}?includeArchived=true"))
            .EnumerateArray().ToList();

        Assert.Equal(["a", "b"], items.Select(i => i.GetProperty("id").GetString()));
        Assert.Equal(2, items[0].GetProperty("latestVersion").GetInt32());
        Assert.Equal("any", items[0].GetProperty("match").GetString());
        Assert.Equal(21, items[0].GetProperty("clauses")[0].GetProperty("value").GetInt32());
        Assert.Equal(2, items[0].GetProperty("usedBy").GetInt32());
        Assert.Equal(0, items[1].GetProperty("usedBy").GetInt32());
        Assert.False(items[0].TryGetProperty("versions", out _));
        Assert.Equal(["a", "b", "c"], all.Select(i => i.GetProperty("id").GetString()));
        Assert.True(all[2].GetProperty("archived").GetBoolean());
        Assert.Equal(2, (await GetAsync(editor, $"{ConditionHost.Conditions}/a")).GetProperty("usedBy").GetInt32());
        Assert.Empty(
            (await GetAsync(editor, $"{ConditionHost.Conditions}?contextSchema=other")).EnumerateArray());
    }

    [Fact]
    public async Task Usages_list_every_draft_and_version_that_pins_the_condition()
    {
        await using var host = await HostAsync();
        using var editor = await host.EditorAsync();
        await CreateConditionAsync(editor);
        await host.AddRuleSetAsync("beta", Using((Adult, 1), (Adult, 1), ("other", 7)), "Beta");
        await host.AddVersionAsync("beta", 1, Using((Adult, 1)), RuleSetVersionStatus.Retired);
        await host.AddVersionAsync("beta", 2, Using((Adult, 2), (Adult, 1)));
        await host.AddRuleSetAsync("alpha", Using((Adult, 2)), "Alpha");

        var usages = (await GetAsync(editor, $"{One}/usages")).EnumerateArray().Select(u => (
            u.GetProperty("ruleSetId").GetString(),
            u.GetProperty("ruleSetName").GetString(),
            u.GetProperty("version").ValueKind == JsonValueKind.Null
                ? (int?)null
                : u.GetProperty("version").GetInt32(),
            u.GetProperty("conditionVersion").GetInt32(),
            u.GetProperty("status").GetString()));

        Assert.Equal(
            [
                ("alpha", "Alpha", null, 2, "Draft"),
                ("beta", "Beta", null, 1, "Draft"),
                ("beta", "Beta", 2, 1, "Published"),
                ("beta", "Beta", 2, 2, "Published"),
                ("beta", "Beta", 1, 1, "Retired"),
            ],
            usages);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_condition_a_published_version_uses_cannot_be_archived(bool archivedRuleSet)
    {
        await using var host = await HostAsync();
        using var editor = await host.EditorAsync();
        await CreateConditionAsync(editor);
        await host.AddRuleSetAsync("loan", null, archived: archivedRuleSet);
        await host.AddVersionAsync("loan", 1, Using((Adult, 1)));

        using var response = await SendAsync(editor, HttpMethod.Post, $"{One}/archive");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("conflict", await response.ReadProblemTypeAsync());
        Assert.False((await GetAsync(editor, One)).GetProperty("archived").GetBoolean());
        Assert.Single(await host.AuditAsync());
    }

    [Fact]
    public async Task Drafts_and_retired_versions_do_not_stop_archiving_which_is_audited_and_final()
    {
        await using var host = await HostAsync();
        using var editor = await host.EditorAsync();
        await CreateConditionAsync(editor);
        await host.AddRuleSetAsync("loan", Using((Adult, 1)));
        await host.AddVersionAsync("loan", 1, Using((Adult, 1)), RuleSetVersionStatus.Retired);

        using var archived = await SendAsync(editor, HttpMethod.Post, $"{One}/archive");
        using var again = await SendAsync(editor, HttpMethod.Post, $"{One}/archive");
        using var version = await SendAsync(editor, HttpMethod.Post, $"{One}/versions", NewVersion());
        using var reuse = await SendAsync(editor, HttpMethod.Post, ConditionHost.Conditions, NewCondition());

        Assert.Equal(HttpStatusCode.NoContent, archived.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, version.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, reuse.StatusCode);
        Assert.True((await GetAsync(editor, One)).GetProperty("archived").GetBoolean());
        var audit = await host.AuditAsync();
        Assert.Equal(2, audit.Count);
        Assert.Equal(
            (AuditAction.ConditionArchived, AuditEntityType.Condition, Adult, (int?)null),
            (audit[1].Action, audit[1].EntityType, audit[1].EntityId, audit[1].EntityVersion));
    }

    [Theory]
    [InlineData("GET", "/nope")]
    [InlineData("GET", "/Not%20A%20Slug")]
    [InlineData("GET", "/nope/usages")]
    [InlineData("POST", "/nope/archive")]
    [InlineData("POST", "/nope/versions")]
    public async Task An_unknown_condition_is_not_found(string method, string path)
    {
        await using var host = await HostAsync();
        using var editor = await host.EditorAsync();

        using var response = await SendAsync(
            editor,
            new HttpMethod(method),
            ConditionHost.Conditions + path,
            path.EndsWith("versions", StringComparison.Ordinal) ? NewVersion() : null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("not-found", await response.ReadProblemTypeAsync());
    }
}
