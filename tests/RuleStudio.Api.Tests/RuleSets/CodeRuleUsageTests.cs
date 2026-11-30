using Microsoft.Extensions.DependencyInjection;
using RuleStudio.Api.Tests.Persistence;
using RuleStudio.Application.Engine;
using RuleStudio.Application.Ports;
using RuleStudio.Domain;
using static RuleStudio.Api.Tests.RuleSets.RuleSetHost;

namespace RuleStudio.Api.Tests.RuleSets;

public sealed class CodeRuleUsageTests(StudioDatabaseServer server)
{
    [Fact]
    public async Task A_rule_is_counted_once_per_rule_set_that_uses_it_in_a_draft_or_published_version()
    {
        await using var host = await RuleSetHost.CreateAsync(server);
        using var editor = await host.EditorAsync();
        foreach (var id in new[] { "drafted", "published", "retired", "archived" })
        {
            await CreateSetAsync(editor, id);
        }

        // "drafted": in its draft twice. "published": in two versions. The others do not count.
        await SaveAsync("drafted", Using("in.draft", "in.draft", "everywhere"));
        await host.PublishAsync("published", 1, graph: Using("in.version", "everywhere"));
        await host.PublishAsync("published", 2, graph: Using("in.version"));
        await host.PublishAsync("retired", 1, RuleSetVersionStatus.Retired, graph: Using("in.retired"));
        await SaveAsync("archived", Using("in.archived", "everywhere"));
        await host.Database.ExecuteAsAdminAsync(
            "update rules.rule_set set archived_at = now(), archived_by = 'a' where id = 'archived'");

        await using var scope = host.Api.Services.CreateAsyncScope();
        var counts = await scope.ServiceProvider.GetRequiredService<ICodeRuleUsage>()
            .CountAsync(TestContext.Current.CancellationToken);

        Assert.Equal(
            [("everywhere", 2), ("in.draft", 1), ("in.version", 1)],
            counts.OrderBy(item => item.Key, StringComparer.Ordinal).Select(item => (item.Key, item.Value)));

        async Task SaveAsync(string id, CanvasGraph graph)
        {
            var (_, etag) = await GetDraftAsync(editor, id);
            using var response = await SendAsync(editor, HttpMethod.Put, $"{Sets}/{id}/draft", Graph(graph), etag);
            Assert.True(response.IsSuccessStatusCode);
        }
    }

    private static CanvasGraph Using(params string[] rules) => CanvasGraph.Empty(Schema) with
    {
        Nodes =
        [
            .. CanvasGraph.Empty(Schema).Nodes,
            .. rules.Select(
                (rule, i) => new GraphNode($"r{i}", GraphNodeTypes.CodeRule, new(0, 0), null, null, rule, null)),
        ],
    };
}
