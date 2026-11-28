using System.Net;
using Microsoft.EntityFrameworkCore;
using RuleStudio.Api.Tests.Conditions;
using RuleStudio.Api.Tests.Persistence;
using RuleStudio.Domain;
using static RuleStudio.Api.Tests.Publishing.PublishHost;
using static RuleStudio.Api.Tests.RuleSets.RuleSetHost;
using static RuleStudio.Api.Tests.Validation.CheckFixtures;

namespace RuleStudio.Api.Tests.Publishing;

/// <summary>
/// What happens at the same time as a publish or an archive. A <see cref="CommandHook"/> runs the other request before
/// a lock is taken; a <see cref="SaveHook"/> starts it while the lock is held, and waits until the database holds it
/// back.
/// </summary>
public sealed class PublishRaceTests(StudioDatabaseServer server)
{
    private const string RuleSetLock = "from rules.rule_set where";
    private const string ConditionLock = "from rules.condition where id = any";

    private static readonly string ArchiveAdult = $"{ConditionHost.One}/archive";

    private static bool Publishes(DbContext context) =>
        context.ChangeTracker.Entries<RuleSetVersion>().Any(entry => entry.State == EntityState.Added);

    private static bool Archives(DbContext context) =>
        context.ChangeTracker.Entries<RuleSet>().Any(entry => entry.State == EntityState.Modified);

    // Review Focus 4.
    [Fact]
    public async Task Of_two_publishes_of_one_draft_exactly_one_makes_a_version()
    {
        var barrier = new LockBarrier();
        await using var host = await PublishHost.CreateAsync(server, Intercept(barrier));
        using var editor = await host.EditorAsync();
        using var pat = await host.PublisherAsync("pat");
        using var paul = await host.PublisherAsync("paul");
        var etag = await PublishableAsync(editor);

        // Both have passed every check before either takes the lock, so only the transaction can tell them apart.
        barrier.Arm(2);
        var responses = await Task.WhenAll(PublishAsync(pat, etag), PublishAsync(paul, etag));

        Assert.Equal(
            [HttpStatusCode.Created, HttpStatusCode.Conflict],
            responses.Select(response => response.StatusCode).Order());
        await AssertProblemAsync(
            responses.Single(response => !response.IsSuccessStatusCode), HttpStatusCode.Conflict, "draft-conflict");
        Assert.Equal(["1|Published"], await host.VersionsAsync());
        Assert.Single(await host.AuditAsync(AuditAction.Published));
        foreach (var response in responses)
        {
            response.Dispose();
        }
    }

    [Fact]
    public async Task A_draft_saved_after_the_checks_is_not_published()
    {
        var hook = new CommandHook();
        await using var host = await PublishHost.CreateAsync(server, Intercept(hook));
        using var editor = await host.EditorAsync();
        using var publisher = await host.PublisherAsync();
        var etag = await PublishableAsync(editor);
        var saved = string.Empty;
        hook.Arm("for update", async () => saved = await SaveAsync(editor, Single("applicant.is-blacklisted")));

        using var response = await PublishAsync(publisher, etag);

        await AssertProblemAsync(response, HttpStatusCode.Conflict, "draft-conflict");
        Assert.Empty(await host.VersionsAsync());
        Assert.Equal(saved, (await GetDraftAsync(editor, Set)).ETag);
    }

    [Theory]
    [InlineData("PUT", HttpStatusCode.Conflict)]
    [InlineData("DELETE", HttpStatusCode.NotFound)]
    public async Task A_save_or_discard_during_a_publish_waits_and_is_then_refused(
        string method, HttpStatusCode outcome)
    {
        var hook = new SaveHook();
        await using var host = await PublishHost.CreateAsync(server, Intercept(hook));
        using var editor = await host.EditorAsync();
        using var publisher = await host.PublisherAsync();
        var etag = await PublishableAsync(editor);
        Task<HttpResponseMessage>? other = null;
        hook.Arm(Publishes, async () =>
        {
            other = SendAsync(
                editor, new HttpMethod(method), DraftPath,
                method == "PUT" ? Graph(Single("applicant.is-blacklisted")) : null,
                method == "PUT" ? etag : null);
            await host.WaitForBlockedStatementAsync();
            Assert.False(other.IsCompleted);
        });

        using var response = await PublishAsync(publisher, etag);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        // It waited for the commit, and then found the draft gone.
        using var refused = await other!;
        Assert.Equal(outcome, refused.StatusCode);
        Assert.Equal(0, await host.CountAsync("rule_set_draft"));
        Assert.Equal(["1|Published"], await host.VersionsAsync());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_save_during_an_archive_waits_and_is_then_refused(bool creating)
    {
        var hook = new SaveHook();
        await using var host = await PublishHost.CreateAsync(server, Intercept(hook));
        using var editor = await host.EditorAsync();
        using var publisher = await host.PublisherAsync();
        if (creating)
        {
            using var discard = await SendAsync(editor, HttpMethod.Delete, DraftPath);
        }

        var (_, etag) = await GetDraftAsync(editor, Set);
        var drafts = await host.CountAsync("rule_set_draft");
        Task<HttpResponseMessage>? save = null;
        hook.Arm(Archives, async () =>
        {
            save = SendAsync(editor, HttpMethod.Put, DraftPath, Graph(Single()), etag);
            await host.WaitForBlockedStatementAsync();
            Assert.False(save.IsCompleted);
        });

        using var response = await SendAsync(publisher, HttpMethod.Post, ArchivePath);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        using var refused = await save!;
        await AssertProblemAsync(refused, HttpStatusCode.Conflict, "conflict");
        Assert.Equal(drafts, await host.CountAsync("rule_set_draft"));
        Assert.Empty(await host.AuditAsync(AuditAction.DraftSaved));
    }

    [Fact]
    public async Task An_archive_that_comes_after_the_checks_stops_the_publish()
    {
        var hook = new CommandHook();
        await using var host = await PublishHost.CreateAsync(server, Intercept(hook));
        using var editor = await host.EditorAsync();
        using var publisher = await host.PublisherAsync();
        var etag = await PublishableAsync(editor);
        hook.Arm(RuleSetLock, async () =>
        {
            using var archive = await SendAsync(publisher, HttpMethod.Post, ArchivePath);
            Assert.Equal(HttpStatusCode.NoContent, archive.StatusCode);
        });

        using var response = await PublishAsync(publisher, etag);

        await AssertProblemAsync(response, HttpStatusCode.Conflict, "conflict");
        Assert.Empty(await host.VersionsAsync());
    }

    [Fact]
    public async Task A_condition_archived_before_the_lock_stops_the_publish()
    {
        var hook = new CommandHook();
        await using var host = await PublishHost.CreateAsync(server, Intercept(hook));
        using var editor = await host.EditorAsync();
        using var publisher = await host.PublisherAsync();
        var etag = await WithConditionAsync(editor);
        hook.Arm(ConditionLock, async () =>
        {
            using var archive = await SendAsync(editor, HttpMethod.Post, ArchiveAdult);
            Assert.Equal(HttpStatusCode.NoContent, archive.StatusCode);
        });

        using var response = await PublishAsync(publisher, etag);

        var body = await AssertProblemAsync(response, HttpStatusCode.UnprocessableEntity, "graph-invalid");
        var problem = Assert.Single(body.GetProperty("problems").EnumerateArray());
        Assert.Equal("condition-unknown", problem.GetProperty("code").GetString());
        Assert.Equal("n-0", problem.GetProperty("nodeId").GetString());
        Assert.Empty(await host.VersionsAsync());
    }

    [Fact]
    public async Task A_condition_cannot_be_archived_while_a_publish_pins_it()
    {
        var hook = new SaveHook();
        await using var host = await PublishHost.CreateAsync(server, Intercept(hook));
        using var editor = await host.EditorAsync();
        using var publisher = await host.PublisherAsync();
        var etag = await WithConditionAsync(editor);
        Task<HttpResponseMessage>? archive = null;
        hook.Arm(Publishes, async () =>
        {
            archive = SendAsync(editor, HttpMethod.Post, ArchiveAdult);
            await host.WaitForBlockedStatementAsync();
            Assert.False(archive.IsCompleted);
        });

        using var response = await PublishAsync(publisher, etag);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var refused = await archive!;
        await AssertProblemAsync(refused, HttpStatusCode.Conflict, "conflict");
    }

    [Fact]
    public async Task A_delete_during_the_first_publish_waits_and_is_then_refused()
    {
        var hook = new SaveHook();
        await using var host = await PublishHost.CreateAsync(server, Intercept(hook));
        using var editor = await host.EditorAsync();
        using var publisher = await host.PublisherAsync();
        var etag = await PublishableAsync(editor);
        Task<HttpResponseMessage>? delete = null;
        hook.Arm(Publishes, async () =>
        {
            delete = SendAsync(editor, HttpMethod.Delete, SetPath);
            await host.WaitForBlockedStatementAsync();
            Assert.False(delete.IsCompleted);
        });

        using var response = await PublishAsync(publisher, etag);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var refused = await delete!;
        await AssertProblemAsync(refused, HttpStatusCode.Conflict, "conflict");
        Assert.Equal(["1|Published"], await host.VersionsAsync());
        Assert.Equal(1, await host.CountAsync("test_case"));
    }

    [Fact]
    public async Task Of_two_retirements_of_one_version_exactly_one_happens()
    {
        var barrier = new LockBarrier();
        await using var host = await PublishHost.CreateAsync(server, Intercept(barrier));
        using var editor = await host.EditorAsync();
        using var publisher = await host.PublisherAsync();
        using var first = await PublishAsync(publisher, await PublishableAsync(editor));

        barrier.Arm(2);
        var path = $"{VersionPath(1)}/retire";
        var responses = await Task.WhenAll(
            SendAsync(publisher, HttpMethod.Post, path, RetireBody()),
            SendAsync(publisher, HttpMethod.Post, path, RetireBody()));

        Assert.Equal(
            [HttpStatusCode.OK, HttpStatusCode.Conflict],
            responses.Select(response => response.StatusCode).Order());
        Assert.Single(await host.AuditAsync(AuditAction.Retired));
        foreach (var response in responses)
        {
            response.Dispose();
        }
    }

    private static async Task<string> WithConditionAsync(HttpClient editor)
    {
        await ConditionHost.CreateConditionAsync(editor);
        return await PublishableAsync(editor, ConditionHost.Using((ConditionHost.Adult, 1)) with
        {
            Edges = [new("e1", "n-0", "decision", null)],
        });
    }
}
