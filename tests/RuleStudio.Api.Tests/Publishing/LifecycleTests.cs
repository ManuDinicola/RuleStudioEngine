using System.Net;
using System.Text.Json;
using RuleStudio.Api.Auth;
using RuleStudio.Api.Tests.Persistence;
using RuleStudio.Domain;
using static RuleStudio.Api.Tests.Publishing.PublishHost;
using static RuleStudio.Api.Tests.RuleSets.RuleSetHost;
using static RuleStudio.Api.Tests.Validation.CheckFixtures;

namespace RuleStudio.Api.Tests.Publishing;

/// <summary>Versions, retiring, restoring and archiving (SPEC 2 section 8).</summary>
public sealed class LifecycleTests(StudioDatabaseServer server)
{
    [Fact]
    public async Task A_version_is_read_with_its_content_and_metadata()
    {
        await using var host = await PublishHost.CreateAsync(server);
        using var editor = await host.EditorAsync();
        using var publisher = await host.PublisherAsync();
        using var viewer = await host.ViewerAsync();
        using var published = await PublishAsync(publisher, await PublishableAsync(editor));

        var version = await ReadAsync(viewer, VersionPath(1));

        Assert.Equal(
            [
                "version", "status", "contextSchema", "evaluationMode", "graph", "expression", "comment",
                "publishedBy", "publishedAt",
            ],
            version.EnumerateObject().Select(member => member.Name));
        Assert.Equal("Published", version.GetProperty("status").GetString());
        Assert.Equal("loan.has-guarantor", version.GetProperty("expression").GetProperty("rule").GetString());
        Assert.Equal(2, version.GetProperty("graph").GetProperty("nodes").GetArrayLength());
        Assert.Equal(Comment, version.GetProperty("comment").GetString());
        Assert.Equal("pat", version.GetProperty("publishedBy").GetString());

        await RetireAsync(publisher, 1);
        version = await ReadAsync(viewer, VersionPath(1));
        Assert.Equal("Retired", version.GetProperty("status").GetString());
        Assert.Equal("pat", version.GetProperty("retiredBy").GetString());
        Assert.True(version.TryGetProperty("retiredAt", out _));
    }

    [Theory]
    [InlineData("GET", "/api/v1/rule-sets/loan/versions/1")]
    [InlineData("GET", "/api/v1/rule-sets/loan/versions/0")]
    [InlineData("GET", "/api/v1/rule-sets/loan/versions/x")]
    [InlineData("GET", "/api/v1/rule-sets/Not_A_Slug/versions/1")]
    [InlineData("POST", "/api/v1/rule-sets/loan/versions/7/retire")]
    [InlineData("POST", "/api/v1/rule-sets/none/versions/1/retire")]
    [InlineData("POST", "/api/v1/rule-sets/loan/versions/7/restore")]
    [InlineData("POST", "/api/v1/rule-sets/none/versions/1/restore")]
    [InlineData("POST", "/api/v1/rule-sets/none/archive")]
    public async Task What_does_not_exist_is_404(string method, string path)
    {
        await using var host = await PublishHost.CreateAsync(server);
        using var publisher = await host.PublisherAsync();

        using var response = await SendAsync(
            publisher,
            new HttpMethod(method),
            path,
            path.EndsWith("retire", StringComparison.Ordinal) ? RetireBody() : null);

        await AssertProblemAsync(response, HttpStatusCode.NotFound, "not-found");
    }

    [Fact]
    public async Task Retiring_gives_the_version_that_is_now_active_and_numbers_are_never_used_again()
    {
        await using var host = await PublishHost.CreateAsync(server);
        using var editor = await host.EditorAsync();
        using var publisher = await host.PublisherAsync();
        using var first = await PublishAsync(publisher, await PublishableAsync(editor));
        Assert.Equal(2, await PublishGraphAsync(editor, publisher, Single()));
        Assert.Equal(3, await PublishGraphAsync(editor, publisher, Single()));

        var middle = await RetireAsync(publisher, 2);
        Assert.Equal(3, middle.GetProperty("activeVersion").GetInt32());
        var top = await RetireAsync(publisher, 3);
        Assert.Equal(1, top.GetProperty("activeVersion").GetInt32());
        var last = await RetireAsync(publisher, 1);
        Assert.False(last.TryGetProperty("activeVersion", out _));

        Assert.Equal(4, await PublishGraphAsync(editor, publisher, Single()));
        Assert.Equal(["1|Retired", "2|Retired", "3|Retired", "4|Published"], await host.VersionsAsync());
        var audit = await host.AuditAsync(AuditAction.Retired);
        Assert.Equal([2, 3, 1], audit.Select(item => item.EntityVersion!.Value));
        Assert.Equal("Wrong threshold", audit[0].Details!.Value.GetProperty("comment").GetString());
    }

    [Theory]
    [InlineData("""{ "comment": "abcd" }""")]
    [InlineData("""{ "comment": "   ab    " }""")]
    [InlineData("""{ }""")]
    [InlineData("""{ "comment": "a long comment with \u0000 in it" }""")]
    [InlineData("""{ "comment": "bad \udc00 text" }""")]
    [InlineData("{ nope")]
    public async Task Retiring_needs_a_comment(string body)
    {
        await using var host = await PublishHost.CreateAsync(server);
        using var editor = await host.EditorAsync();
        using var publisher = await host.PublisherAsync();
        using var first = await PublishAsync(publisher, await PublishableAsync(editor));

        using var response = await SendAsync(publisher, HttpMethod.Post, $"{VersionPath(1)}/retire", body);

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, "request-invalid");
        Assert.Equal(["1|Published"], await host.VersionsAsync());
    }

    [Fact]
    public async Task Restoring_a_version_replaces_the_draft_with_its_graph()
    {
        await using var host = await PublishHost.CreateAsync(server);
        using var editor = await host.EditorAsync();
        using var publisher = await host.PublisherAsync();
        using var first = await PublishAsync(publisher, await PublishableAsync(editor));

        // No draft: restore creates it. Then another graph replaces it, and a restore replaces that.
        using var created = await SendAsync(editor, HttpMethod.Post, $"{VersionPath(1)}/restore");
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var replaced = await SaveAsync(editor, Single("applicant.is-blacklisted"));
        using var stale = await SendAsync(
            editor,
            HttpMethod.Post,
            $"{VersionPath(1)}/restore",
            ifMatch: created.Headers.GetValues("ETag").Single());
        await AssertProblemAsync(stale, HttpStatusCode.Conflict, "draft-conflict");
        using var other = await host.EditorAsync("ed");
        using var response = await SendAsync(
            other, HttpMethod.Post, $"{VersionPath(1)}/restore", ifMatch: replaced);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.ReadJsonAsync();
        Assert.True(body.GetProperty("exists").GetBoolean());
        Assert.Equal(1, body.GetProperty("basedOnVersion").GetInt32());
        Assert.Equal("ed", body.GetProperty("updatedBy").GetString());
        Assert.Equal(
            "loan.has-guarantor", body.GetProperty("graph").GetProperty("nodes")[1].GetProperty("rule").GetString());
        var etag = response.Headers.GetValues("ETag").Single();
        Assert.Equal(etag, (await GetDraftAsync(editor, Set)).ETag);
        var audit = await host.AuditAsync(AuditAction.Restored);
        Assert.Equal(["eve", "ed"], audit.Select(item => item.Actor));
        Assert.All(audit, item => Assert.Equal(1, item.EntityVersion));
        using var published = await PublishAsync(publisher, etag);
        Assert.Equal(2, (await published.ReadJsonAsync()).GetProperty("version").GetInt32());
    }

    [Fact]
    public async Task With_four_eyes_the_one_who_restored_cannot_publish()
    {
        await using var host = await PublishHost.CreateAsync(
            server, settings: new Dictionary<string, string> { ["RuleStudio:RequireFourEyes"] = "true" });
        using var editor = await host.EditorAsync();
        using var publisher = await host.PublisherAsync();
        using var first = await PublishAsync(publisher, await PublishableAsync(editor));
        using var restored = await SendAsync(publisher, HttpMethod.Post, $"{VersionPath(1)}/restore");

        using var response = await PublishAsync(publisher, restored.Headers.GetValues("ETag").Single());

        await AssertProblemAsync(response, HttpStatusCode.Forbidden, "four-eyes-required");
    }

    [Fact]
    public async Task Archiving_retires_every_version_hides_the_rule_set_and_closes_it()
    {
        await using var host = await PublishHost.CreateAsync(server);
        using var editor = await host.EditorAsync();
        using var publisher = await host.PublisherAsync();
        using var first = await PublishAsync(publisher, await PublishableAsync(editor));
        await PublishGraphAsync(editor, publisher, Single());
        await RetireAsync(publisher, 1);
        var etag = await SaveAsync(editor, Single());

        using var response = await SendAsync(publisher, HttpMethod.Post, ArchivePath);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(["1|Retired", "2|Retired"], await host.VersionsAsync());
        Assert.Equal(
            ["pat|pat"],
            await host.Database.QueryAsync(
                "select s.archived_by, v.retired_by from rules.rule_set s "
                + "join rules.rule_set_version v on v.rule_set_id = s.id where v.version = 2"));
        Assert.Equal(0, (await ReadAsync(editor, Sets)).GetArrayLength());
        Assert.Equal(1, (await ReadAsync(editor, $"{Sets}?includeArchived=true")).GetArrayLength());
        var audit = Assert.Single(await host.AuditAsync(AuditAction.Archived));
        Assert.Equal(AuditEntityType.RuleSet, audit.EntityType);
        Assert.Equal("[2]", audit.Details!.Value.GetProperty("retiredVersions").GetRawText());

        // The draft can be read; nothing can be changed.
        Assert.Equal(etag, (await GetDraftAsync(editor, Set)).ETag);
        using var publish = await PublishAsync(publisher, etag);
        await AssertProblemAsync(publish, HttpStatusCode.Conflict, "conflict");
        using var save = await SendAsync(editor, HttpMethod.Put, DraftPath, Graph(Single()), etag);
        await AssertProblemAsync(save, HttpStatusCode.Conflict, "conflict");
        using var restore = await SendAsync(editor, HttpMethod.Post, $"{VersionPath(1)}/restore");
        await AssertProblemAsync(restore, HttpStatusCode.Conflict, "conflict");
        using var retire = await SendAsync(publisher, HttpMethod.Post, $"{VersionPath(1)}/retire", RetireBody());
        await AssertProblemAsync(retire, HttpStatusCode.Conflict, "conflict");
        using var again = await SendAsync(publisher, HttpMethod.Post, ArchivePath);
        await AssertProblemAsync(again, HttpStatusCode.Conflict, "conflict");
        Assert.Equal(["1|Retired", "2|Retired"], await host.VersionsAsync());
    }

    [Theory]
    [InlineData("publish", StudioRoles.Viewer)]
    [InlineData("publish", StudioRoles.Editor)]
    [InlineData("versions/1/retire", StudioRoles.Viewer)]
    [InlineData("versions/1/retire", StudioRoles.Editor)]
    [InlineData("versions/1/restore", StudioRoles.Viewer)]
    [InlineData("archive", StudioRoles.Viewer)]
    [InlineData("archive", StudioRoles.Editor)]
    public async Task A_role_that_is_too_low_is_403_and_changes_nothing(string action, string role)
    {
        await using var host = await PublishHost.CreateAsync(server);
        using var editor = await host.EditorAsync();
        using var publisher = await host.PublisherAsync();
        using var first = await PublishAsync(publisher, await PublishableAsync(editor));
        var etag = await SaveAsync(editor, Single());
        using var client = await host.Api.CreateClientAsync("lou", role);
        var body = action switch
        {
            "publish" => PublishBody(etag),
            "versions/1/retire" => RetireBody(),
            _ => null,
        };

        using var response = await SendAsync(client, HttpMethod.Post, $"{SetPath}/{action}", body);

        await AssertProblemAsync(response, HttpStatusCode.Forbidden, "forbidden");
        Assert.Equal(["1|Published"], await host.VersionsAsync());
        Assert.Equal(etag, (await GetDraftAsync(editor, Set)).ETag);
    }

    private static async Task<JsonElement> ReadAsync(HttpClient client, string path)
    {
        using var response = await client.GetPathAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadJsonAsync();
    }

    private static async Task<JsonElement> RetireAsync(HttpClient publisher, int version)
    {
        using var response = await SendAsync(
            publisher, HttpMethod.Post, $"{VersionPath(version)}/retire", RetireBody());
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadJsonAsync();
    }
}
