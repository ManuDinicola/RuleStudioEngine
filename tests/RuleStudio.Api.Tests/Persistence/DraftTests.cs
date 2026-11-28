using System.Globalization;
using Microsoft.EntityFrameworkCore;
using RuleStudio.Domain;

namespace RuleStudio.Api.Tests.Persistence;

/// <summary>The draft's <c>xmin</c> row version and the change tracking of the graph column.</summary>
public sealed class DraftTests(StudioDatabaseServer server)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_database_gives_a_new_version_on_every_write()
    {
        await using var database = await WithDraftAsync();
        await using var context = database.CreateContext();
        var draft = await context.Drafts.SingleAsync(Ct);
        var first = draft.Version;

        draft.UpdatedBy = "bob";
        await context.SaveChangesAsync(Ct);

        Assert.NotEqual(0u, first);
        Assert.NotEqual(first, draft.Version);
        Assert.Equal(
            [draft.Version.ToString(CultureInfo.InvariantCulture)],
            await database.QueryAsync("select xmin::text from rules.rule_set_draft"));
    }

    [Fact]
    public async Task Saving_a_stale_draft_throws_and_keeps_the_first_save()
    {
        await using var database = await WithDraftAsync();
        await using var first = database.CreateContext();
        await using var second = database.CreateContext();
        var mine = await first.Drafts.SingleAsync(Ct);
        var theirs = await second.Drafts.SingleAsync(Ct);
        mine.UpdatedBy = "cleo";
        await first.SaveChangesAsync(Ct);

        theirs.UpdatedBy = "bob";

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync(Ct));
        Assert.Equal(["cleo"], await database.QueryAsync("select updated_by from rules.rule_set_draft"));
    }

    [Fact]
    public async Task Deleting_a_stale_draft_throws()
    {
        await using var database = await WithDraftAsync();
        await using var first = database.CreateContext();
        await using var second = database.CreateContext();
        var mine = await first.Drafts.SingleAsync(Ct);
        var theirs = await second.Drafts.SingleAsync(Ct);
        mine.UpdatedBy = "bob";
        await first.SaveChangesAsync(Ct);

        second.Remove(theirs);

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync(Ct));
    }

    // How a save with If-Match works: the version the caller saw becomes the original value.
    [Fact]
    public async Task A_save_that_expects_another_version_throws()
    {
        await using var database = await WithDraftAsync();
        await using var context = database.CreateContext();
        var draft = await context.Drafts.SingleAsync(Ct);

        context.Entry(draft).Property(d => d.Version).OriginalValue = draft.Version - 1;
        draft.UpdatedBy = "bob";

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => context.SaveChangesAsync(Ct));
    }

    [Fact]
    public async Task An_equal_graph_is_not_a_change()
    {
        await using var database = await WithDraftAsync();
        await using var context = database.CreateContext();
        var draft = await context.Drafts.SingleAsync(Ct);

        draft.Graph = draft.Graph with { Nodes = [.. draft.Graph.Nodes], Edges = [.. draft.Graph.Edges] };

        Assert.False(context.ChangeTracker.HasChanges());
    }

    [Fact]
    public async Task A_change_inside_a_graph_list_is_saved()
    {
        await using var database = await WithDraftAsync();
        await using (var context = database.CreateContext())
        {
            var draft = await context.Drafts.SingleAsync(Ct);

            // The loaded list itself, changed in place: only a comparison with a deep copy can see this.
            Assert.IsType<List<GraphNode>>(draft.Graph.Nodes)
                .Add(new("late", GraphNodeTypes.Gate, new(1, 1), GateOperators.And, null, null, null));
            await context.SaveChangesAsync(Ct);
        }

        await using var reader = database.CreateContext();

        Assert.Contains((await reader.Drafts.SingleAsync(Ct)).Graph.Nodes, node => node.Id == "late");
    }

    private async Task<StudioDatabase> WithDraftAsync()
    {
        var database = await server.CreateDatabaseAsync();
        await using var context = database.CreateContext();
        context.AddRange(Entities.RuleSet(), Entities.Draft(Entities.Graph()));
        await context.SaveChangesAsync(Ct);
        return database;
    }
}
