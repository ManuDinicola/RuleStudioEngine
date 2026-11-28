using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using RuleStudio.Api.Auth;
using RuleStudio.Api.Tests.Persistence;
using RuleStudio.Application.RuleSets;
using RuleStudio.Domain;
using static RuleStudio.Api.Tests.RuleSets.RuleSetHost;

namespace RuleStudio.Api.Tests.RuleSets;

public sealed class RuleSetTests(StudioDatabaseServer server)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Creating_a_rule_set_stores_it_with_an_empty_draft_and_audits_it()
    {
        await using var host = await RuleSetHost.CreateAsync(server);
        using var editor = await host.EditorAsync();

        using var response = await SendAsync(
            editor, HttpMethod.Post, Sets, NewSet("loan.eligibility", " Loan ", "Can they borrow?"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal($"{Sets}/loan.eligibility", response.Headers.Location?.OriginalString);
        var created = await response.ReadJsonAsync();
        Assert.Equal("Loan", created.GetProperty("name").GetString());
        Assert.Equal("Can they borrow?", created.GetProperty("description").GetString());
        Assert.True(created.GetProperty("hasDraft").GetBoolean());
        Assert.Empty(created.GetProperty("versions").EnumerateArray());

        var (draft, etag) = await GetDraftAsync(editor, "loan.eligibility");
        Assert.True(draft.GetProperty("exists").GetBoolean());
        Assert.Equal("eve", draft.GetProperty("updatedBy").GetString());
        Assert.Equal(JsonValueKind.Null, draft.GetProperty("basedOnVersion").ValueKind);
        var node = Assert.Single(draft.GetProperty("graph").GetProperty("nodes").EnumerateArray());
        Assert.Equal("decision", node.GetProperty("id").GetString());
        Assert.Matches("^\"[0-9]+\"$", etag);

        var audit = Assert.Single(await host.AuditAsync());
        Assert.Equal(
            (AuditAction.RuleSetCreated, AuditEntityType.RuleSet, "loan.eligibility", "eve"),
            (audit.Action, audit.EntityType, audit.EntityId, audit.Actor));
        Assert.Null(audit.EntityVersion);
        Assert.Null(audit.Details);
    }

    [Fact]
    public async Task A_second_rule_set_with_the_same_id_is_a_conflict_and_is_not_audited()
    {
        await using var host = await RuleSetHost.CreateAsync(server);
        using var editor = await host.EditorAsync();
        await CreateSetAsync(editor, "loan");

        using var response = await SendAsync(editor, HttpMethod.Post, Sets, NewSet("loan"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("conflict", await response.ReadProblemTypeAsync());
        Assert.Single(await host.AuditAsync());
    }

    [Fact]
    public async Task The_list_shows_the_state_of_each_rule_set()
    {
        await using var host = await RuleSetHost.CreateAsync(server);
        using var editor = await host.EditorAsync();
        await CreateSetAsync(editor, "alpha", "Alpha");
        await CreateSetAsync(editor, "beta", "Beta");
        await host.PublishAsync("beta", 1, by: "pat", minutes: 10);
        await host.PublishAsync("beta", 2, by: "quinn", minutes: 20);
        await host.PublishAsync("beta", 3, RuleSetVersionStatus.Retired, by: "rae", minutes: 30);
        await host.Database.ExecuteAsAdminAsync("delete from rules.rule_set_draft where rule_set_id = 'beta'");
        using var viewer = await host.ViewerAsync();

        var items = await ListAsync(viewer, "");

        Assert.Equal(["alpha", "beta"], items.Select(Id));
        var alpha = items[0];
        Assert.Equal("Alpha", alpha.GetProperty("name").GetString());
        Assert.Equal(Schema, alpha.GetProperty("contextSchema").GetString());
        Assert.Equal(JsonValueKind.Null, alpha.GetProperty("activeVersion").ValueKind);
        Assert.True(alpha.GetProperty("hasDraft").GetBoolean());
        Assert.Equal("eve", alpha.GetProperty("draftUpdatedBy").GetString());
        Assert.True(alpha.GetProperty("draftUpdatedAt").GetDateTimeOffset() > DateTimeOffset.UnixEpoch);
        Assert.Equal(JsonValueKind.Null, alpha.GetProperty("lastPublishedBy").ValueKind);
        Assert.False(alpha.GetProperty("archived").GetBoolean());

        var beta = items[1];
        Assert.Equal(2, beta.GetProperty("activeVersion").GetInt32());
        Assert.False(beta.GetProperty("hasDraft").GetBoolean());
        Assert.Equal(JsonValueKind.Null, beta.GetProperty("draftUpdatedBy").ValueKind);
        Assert.Equal("rae", beta.GetProperty("lastPublishedBy").GetString());
        Assert.Equal(Entities.Now.AddMinutes(30), beta.GetProperty("lastPublishedAt").GetDateTimeOffset());
    }

    [Fact]
    public async Task The_list_can_be_searched_and_filtered()
    {
        await using var host = await RuleSetHost.CreateAsync(server);
        using var editor = await host.EditorAsync();
        await CreateSetAsync(editor, "loan.eligibility", "Home Loan");
        await CreateSetAsync(editor, "card", "Credit card 100%");
        await CreateSetAsync(editor, "old", "Old loan");
        await host.Database.ExecuteAsAdminAsync(
            "update rules.rule_set set archived_at = now(), archived_by = 'a' where id = 'old'");
        using var viewer = await host.ViewerAsync();

        // Ordered by name: "Credit card 100%", "Home Loan", "Old loan".
        Assert.Equal(["card", "loan.eligibility"], (await ListAsync(viewer, "")).Select(Id));
        Assert.Equal(["loan.eligibility"], (await ListAsync(viewer, "?search=lOaN")).Select(Id));
        Assert.Equal(["loan.eligibility"], (await ListAsync(viewer, "?search=eligib")).Select(Id));
        Assert.Equal(["card"], (await ListAsync(viewer, "?search=100%25")).Select(Id));
        Assert.Empty(await ListAsync(viewer, "?search=%25card"));
        Assert.Empty(await ListAsync(viewer, "?search=_oan"));
        Assert.Empty(await ListAsync(viewer, "?search=%5C"));
        Assert.Equal(2, (await ListAsync(viewer, $"?contextSchema={Schema}")).Count);
        Assert.Empty(await ListAsync(viewer, "?contextSchema=other"));
        var all = await ListAsync(viewer, "?includeArchived=true&search=loan");
        Assert.Equal(["loan.eligibility", "old"], all.Select(Id));
        Assert.True(all[1].GetProperty("archived").GetBoolean());
    }

    [Fact]
    public async Task The_detail_lists_the_versions_newest_first()
    {
        await using var host = await RuleSetHost.CreateAsync(server);
        using var editor = await host.EditorAsync();
        await CreateSetAsync(editor, "loan");
        await host.PublishAsync("loan", 1);
        await host.PublishAsync("loan", 2, RuleSetVersionStatus.Retired);
        using var viewer = await host.ViewerAsync();

        using var response = await viewer.GetPathAsync($"{Sets}/loan");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var detail = await response.ReadJsonAsync();
        Assert.Equal("loan", Id(detail));
        Assert.Equal(1, detail.GetProperty("activeVersion").GetInt32());
        var versions = detail.GetProperty("versions").EnumerateArray().ToList();
        Assert.Equal([2, 1], versions.Select(item => item.GetProperty("version").GetInt32()));
        Assert.Equal("Retired", versions[0].GetProperty("status").GetString());
        Assert.Equal("Published", versions[1].GetProperty("status").GetString());
        Assert.Equal("pat", versions[1].GetProperty("publishedBy").GetString());
        Assert.Equal(Entities.Now.AddMinutes(1), versions[1].GetProperty("publishedAt").GetDateTimeOffset());
        Assert.Equal("Version 1", versions[1].GetProperty("comment").GetString());
        Assert.All(versions, item => Assert.False(item.GetProperty("broken").GetBoolean()));
    }

    [Fact]
    public async Task Deleting_a_never_published_rule_set_removes_its_content_and_audits_it()
    {
        await using var host = await RuleSetHost.CreateAsync(server);
        using var editor = await host.EditorAsync();
        await CreateSetAsync(editor, "loan");
        await using (var context = host.Database.CreateContext())
        {
            context.TestCases.Add(new TestCase
            {
                Id = Guid.CreateVersion7(),
                RuleSetId = "loan",
                Name = "adult",
                Context = Entities.Json("""{ "applicant": { "name": "secret" } }"""),
                ExpectedDecision = true,
                UpdatedAt = Entities.Now,
                UpdatedBy = "eve",
            });
            await context.SaveChangesAsync(Ct);
        }

        using var response = await SendAsync(editor, HttpMethod.Delete, $"{Sets}/loan");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(["0|0|0"], await host.Database.QueryAsync(
            "select (select count(*) from rules.rule_set), (select count(*) from rules.rule_set_draft), "
            + "(select count(*) from rules.test_case)"));
        var audit = (await host.AuditAsync())[^1];
        Assert.Equal(
            (AuditAction.Archived, AuditEntityType.RuleSet, "loan", "eve"),
            (audit.Action, audit.EntityType, audit.EntityId, audit.Actor));
        Assert.Equal("""{"deleted": true}""", audit.Details?.GetRawText());
    }

    [Fact]
    public async Task A_rule_set_with_a_version_cannot_be_deleted_even_when_retired()
    {
        await using var host = await RuleSetHost.CreateAsync(server);
        using var editor = await host.EditorAsync();
        await CreateSetAsync(editor, "loan");
        await host.PublishAsync("loan", 1, RuleSetVersionStatus.Retired);

        using var response = await SendAsync(editor, HttpMethod.Delete, $"{Sets}/loan");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("conflict", await response.ReadProblemTypeAsync());
        Assert.Single(await host.AuditAsync());
        Assert.Single(await ListAsync(editor, ""));
    }

    [Theory]
    [InlineData("GET", "")]
    [InlineData("DELETE", "")]
    [InlineData("GET", "/draft")]
    [InlineData("PUT", "/draft")]
    [InlineData("DELETE", "/draft")]
    public async Task An_unknown_rule_set_is_not_found(string method, string suffix)
    {
        await using var host = await RuleSetHost.CreateAsync(server);
        using var editor = await host.EditorAsync();

        foreach (var id in new[] { "nope", "Not%20A%20Slug", new string('a', 5000) })
        {
            using var response = await SendAsync(
                editor, new HttpMethod(method), $"{Sets}/{id}{suffix}",
                method == "PUT" ? Graph() : null, method == "PUT" ? "\"new\"" : null);

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal("not-found", await response.ReadProblemTypeAsync());
        }
    }

    // The servers refuse U+0000 in a path themselves, so the service's own check is called directly.
    [Fact]
    public async Task An_id_with_unstorable_text_is_invalid()
    {
        await using var api = new StudioApi();
        await using var scope = api.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<RuleSetService>();

        foreach (var id in new[] { "a" + (char)0, "a" + (char)0xD800 })
        {
            Assert.Equal(RuleSetError.Invalid, (await service.GetAsync(id, Ct)).Error);
            Assert.Equal(RuleSetError.Invalid, (await service.DeleteAsync(id, Ct)).Error);
            Assert.Equal(RuleSetError.Invalid, (await service.GetDraftAsync(id, Ct)).Error);
            Assert.Equal(RuleSetError.Invalid, (await service.DiscardDraftAsync(id, null, Ct)).Error);
            Assert.Equal(
                RuleSetError.Invalid,
                (await service.SaveDraftAsync(id, CanvasGraph.Empty(Schema), RuleSetService.NewETag, Ct)).Error);
        }
    }

    // Cases are JSON text: the escapes reach Studio as written.
    [Theory]
    [InlineData("""{ "name": "N", "contextSchema": "loan-application" }""")]
    [InlineData("""{ "id": "Loan", "name": "N", "contextSchema": "loan-application" }""")]
    [InlineData("""{ "id": "loan\n", "name": "N", "contextSchema": "loan-application" }""")]
    [InlineData("""{ "id": "loan\u0000", "name": "N", "contextSchema": "loan-application" }""")]
    [InlineData("""{ "id": "loan", "contextSchema": "loan-application" }""")]
    [InlineData("""{ "id": "loan", "name": "  ", "contextSchema": "loan-application" }""")]
    [InlineData("""{ "id": "loan", "name": "a\u0000b", "contextSchema": "loan-application" }""")]
    [InlineData("""{ "id": "loan", "name": "a\ud800b", "contextSchema": "loan-application" }""")]
    [InlineData("""{ "id": "loan", "name": "N", "description": "\udc00", "contextSchema": "loan-application" }""")]
    [InlineData("""{ "id": "loan", "name": "N", "description": "\u0000", "contextSchema": "loan-application" }""")]
    [InlineData("""{ "id": "loan", "name": "N", "contextSchema": "loan-application", "\ud800": 1 }""")]
    [InlineData("""{ "id": "loan", "name": "N", "contextSchema": "loan-application", "x": ["\u0000"] }""")]
    [InlineData("""{ "id": "loan", "name": "N", "contextSchema": "loan-application\u0000" }""")]
    [InlineData("""{ "id": "loan", "name": "N" }""")]
    [InlineData("""{ "id": "loan", "name": "N", "contextSchema": "unknown" }""")]
    [InlineData("""{ "id": "loan", "name": "N", "contextSchema": "Loan-Application" }""")]
    [InlineData("""{ "id": 5, "name": "N", "contextSchema": "loan-application" }""")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("")]
    [InlineData("{")]
    public async Task A_bad_new_rule_set_is_refused(string body)
    {
        await using var host = await RuleSetHost.CreateAsync(server);
        using var editor = await host.EditorAsync();

        using var response = await SendAsync(editor, HttpMethod.Post, Sets, body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("request-invalid", await response.ReadProblemTypeAsync());
        Assert.Empty(await host.AuditAsync());
    }

    [Fact]
    public async Task Too_long_text_is_refused_and_the_longest_allowed_is_kept()
    {
        await using var host = await RuleSetHost.CreateAsync(server);
        using var editor = await host.EditorAsync();

        foreach (var body in new[]
        {
            NewSet(new string('a', 101)),
            NewSet("loan", new string('n', 201)),
            NewSet("loan", "N", new string('d', 2001)),
        })
        {
            using var refused = await SendAsync(editor, HttpMethod.Post, Sets, body);
            Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        }

        using var response = await SendAsync(
            editor, HttpMethod.Post, Sets,
            NewSet(new string('a', 100), new string('n', 200), new string('d', 2000)));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Theory]
    [InlineData("?search=a%00b")]
    [InlineData("?contextSchema=a%00b")]
    [InlineData("?includeArchived=maybe")]
    public async Task A_bad_list_query_is_refused(string query)
    {
        await using var host = await RuleSetHost.CreateAsync(server);
        using var viewer = await host.ViewerAsync();

        using var response = await viewer.GetPathAsync(Sets + query);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("request-invalid", await response.ReadProblemTypeAsync());
    }

    [Fact]
    public async Task An_unreachable_engine_creates_nothing()
    {
        await using var database = await server.CreateDatabaseAsync();
        await using var api = new StudioApi().WithDatabase(database)
            .WithSetting("RuleStudio:Engine:BaseUrl", "http://127.0.0.1:1");
        using var editor = await api.CreateClientAsync("eve", StudioRoles.Editor);

        using var response = await SendAsync(editor, HttpMethod.Post, Sets, NewSet("loan"));

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Equal("engine-unavailable", await response.ReadProblemTypeAsync());
        Assert.Equal(["0"], await database.QueryAsync("select count(*) from rules.rule_set"));
    }

    [Fact]
    public async Task The_endpoints_are_in_the_OpenAPI_document()
    {
        await using var api = new StudioApi();
        using var client = api.CreateAnonymousClient();

        using var response = await client.GetPathAsync("/openapi/v1.json");

        var paths = (await response.ReadJsonAsync()).GetProperty("paths");
        Assert.True(paths.GetProperty("/api/v1/rule-sets").TryGetProperty("get", out _));
        Assert.True(paths.GetProperty("/api/v1/rule-sets").GetProperty("post").TryGetProperty("requestBody", out _));
        Assert.True(paths.GetProperty("/api/v1/rule-sets/{id}").TryGetProperty("delete", out _));
        var draft = paths.GetProperty("/api/v1/rule-sets/{id}/draft");
        Assert.True(draft.GetProperty("put").TryGetProperty("requestBody", out _));
        Assert.True(draft.TryGetProperty("get", out _));
        Assert.True(draft.TryGetProperty("delete", out _));
    }

    private static string Id(JsonElement item) => item.GetProperty("id").GetString()!;

    private static async Task<List<JsonElement>> ListAsync(HttpClient client, string query)
    {
        using var response = await client.GetPathAsync(Sets + query);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return [.. (await response.ReadJsonAsync()).EnumerateArray()];
    }
}
