using System.Net;
using Microsoft.EntityFrameworkCore;
using RuleStudio.Api.Tests.Persistence;
using RuleStudio.Domain;
using static RuleStudio.Api.Tests.Publishing.PublishHost;
using static RuleStudio.Api.Tests.RuleSets.RuleSetHost;
using static RuleStudio.Api.Tests.Validation.CheckFixtures;

namespace RuleStudio.Api.Tests.Publishing;

/// <summary>
/// The entity tag of a draft that is not stored names the versions it starts from, so that a save or restore made from
/// an older state is a conflict and cannot silently undo a publish or a retirement.
/// </summary>
public sealed class NewDraftTagTests(StudioDatabaseServer server)
{
    [Fact]
    public async Task A_publish_between_reading_and_the_first_save_is_a_conflict()
    {
        await using var host = await PublishHost.CreateAsync(server);
        using var ann = await host.EditorAsync("ann");
        using var bob = await host.EditorAsync("bob");
        using var publisher = await host.PublisherAsync();
        await PublishFirstAsync(bob, publisher);
        var (_, stale) = await GetDraftAsync(ann, Set);
        Assert.Equal("\"new-1-1\"", stale);
        await PublishGraphAsync(bob, publisher, Single());

        using var save = await SendAsync(ann, HttpMethod.Put, DraftPath, Graph(Single()), stale);

        await AssertProblemAsync(save, HttpStatusCode.Conflict, "draft-conflict");
        Assert.Equal(0, await host.CountAsync("rule_set_draft"));

        // What is read now can be saved.
        var (_, current) = await GetDraftAsync(ann, Set);
        Assert.Equal("\"new-2-2\"", current);
        using var again = await SendAsync(ann, HttpMethod.Put, DraftPath, Graph(Single()), current);
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
    }

    [Theory]
    [InlineData(2, "\"new-2-1\"")]
    [InlineData(1, "\"new-1-0\"")]
    public async Task A_retirement_between_reading_and_the_first_save_is_a_conflict(int published, string after)
    {
        await using var host = await PublishHost.CreateAsync(server);
        using var editor = await host.EditorAsync();
        using var publisher = await host.PublisherAsync();
        await PublishFirstAsync(editor, publisher);
        if (published == 2)
        {
            await PublishGraphAsync(editor, publisher, Single());
        }

        var (_, stale) = await GetDraftAsync(editor, Set);
        await RetireAsync(publisher, published);

        using var save = await SendAsync(editor, HttpMethod.Put, DraftPath, Graph(Single()), stale);

        await AssertProblemAsync(save, HttpStatusCode.Conflict, "draft-conflict");
        Assert.Equal(0, await host.CountAsync("rule_set_draft"));
        Assert.Equal(after, (await GetDraftAsync(editor, Set)).ETag);
    }

    [Fact]
    public async Task A_restore_or_publish_with_a_tag_of_older_versions_is_a_conflict()
    {
        await using var host = await PublishHost.CreateAsync(server);
        using var editor = await host.EditorAsync();
        using var publisher = await host.PublisherAsync();
        await PublishFirstAsync(editor, publisher);
        var (_, stale) = await GetDraftAsync(editor, Set);
        await PublishGraphAsync(editor, publisher, Single());

        using var restore = await SendAsync(
            publisher, HttpMethod.Post, $"{VersionPath(1)}/restore", ifMatch: stale);

        await AssertProblemAsync(restore, HttpStatusCode.Conflict, "draft-conflict");
        Assert.Equal(0, await host.CountAsync("rule_set_draft"));

        // There is no stored draft to publish, whichever tag of none is named.
        var (_, current) = await GetDraftAsync(editor, Set);
        using var publish = await PublishAsync(publisher, current);
        await AssertProblemAsync(publish, HttpStatusCode.Conflict, "draft-conflict");

        using var restored = await SendAsync(
            publisher, HttpMethod.Post, $"{VersionPath(1)}/restore", ifMatch: current);
        Assert.Equal(HttpStatusCode.OK, restored.StatusCode);
    }

    // The save reads the versions under the rule set's lock, so a retirement that is committing cannot slip past.
    [Fact]
    public async Task A_first_save_during_a_retirement_waits_and_is_then_refused()
    {
        var hook = new SaveHook();
        await using var host = await PublishHost.CreateAsync(server, Intercept(hook));
        using var editor = await host.EditorAsync();
        using var publisher = await host.PublisherAsync();
        await PublishFirstAsync(editor, publisher);
        var (_, etag) = await GetDraftAsync(editor, Set);
        Task<HttpResponseMessage>? save = null;
        hook.Arm(
            context => context.ChangeTracker.Entries<RuleSetVersion>()
                .Any(entry => entry.State == EntityState.Modified),
            async () =>
            {
                save = SendAsync(editor, HttpMethod.Put, DraftPath, Graph(Single()), etag);
                await host.WaitForBlockedStatementAsync();
                Assert.False(save.IsCompleted);
            });

        await RetireAsync(publisher, 1);

        using var refused = await save!;
        await AssertProblemAsync(refused, HttpStatusCode.Conflict, "draft-conflict");
        Assert.Equal(0, await host.CountAsync("rule_set_draft"));
    }

    private static async Task PublishFirstAsync(HttpClient editor, HttpClient publisher)
    {
        using var response = await PublishAsync(publisher, await PublishableAsync(editor));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    private static async Task RetireAsync(HttpClient publisher, int version)
    {
        using var response = await SendAsync(
            publisher, HttpMethod.Post, $"{VersionPath(version)}/retire", RetireBody());
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
