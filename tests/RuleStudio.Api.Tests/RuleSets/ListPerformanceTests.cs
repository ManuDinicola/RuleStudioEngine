using System.Diagnostics;
using System.Globalization;
using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RuleStudio.Api.Tests.Persistence;
using RuleStudio.Infrastructure.Persistence;
using static RuleStudio.Api.Tests.RuleSets.RuleSetHost;

namespace RuleStudio.Api.Tests.RuleSets;

public sealed class ListPerformanceTests(StudioDatabaseServer server)
{
    [Fact]
    public async Task Listing_500_rule_sets_takes_at_most_two_queries_and_meets_the_time_target()
    {
        var commands = new CommandCounter();
        await using var host = await RuleSetHost.CreateAsync(
            server,
            services => services.ConfigureDbContext<RuleStudioDbContext>(options => options.AddInterceptors(commands)));
        await host.Database.ExecuteAsAdminAsync("""
            insert into rules.rule_set (id, name, context_schema, created_at, created_by)
              select 'set-' || i, 'Set ' || i, 'loan-application', now(), 'seed' from generate_series(1, 500) i;
            insert into rules.rule_set_draft (rule_set_id, graph, updated_at, updated_by)
              select id, jsonb_build_object('schemaVersion', 1, 'contextSchema', context_schema,
                'evaluationMode', 'Full', 'nodes', '[]'::jsonb, 'edges', '[]'::jsonb), now(), 'seed'
              from rules.rule_set;
            insert into rules.rule_set_version (rule_set_id, version, context_schema, evaluation_mode, expression, graph,
                status, comment, published_at, published_by)
              select s.id, v, s.context_schema, 'Full', '{}', '{}', 'Published', 'seeded', now(), 'seed'
              from rules.rule_set s, generate_series(1, 10) v;
            """);
        using var viewer = await host.ViewerAsync();
        using (var warmUp = await viewer.GetPathAsync(Sets))
        {
            Assert.Equal(HttpStatusCode.OK, warmUp.StatusCode);
        }

        commands.Reset();
        var watch = Stopwatch.StartNew();
        using var response = await viewer.GetPathAsync(Sets);
        var items = await response.ReadJsonAsync();
        watch.Stop();

        Assert.Equal(500, items.GetArrayLength());
        Assert.All(items.EnumerateArray(), item => Assert.Equal(10, item.GetProperty("activeVersion").GetInt32()));
        Assert.InRange(commands.Count, 1, 2);

        // The target is 1 s. A shared build machine running other tests gets a generous margin over it.
        var measured = string.Create(CultureInfo.InvariantCulture, $"The list took {watch.ElapsedMilliseconds} ms.");
        TestContext.Current.TestOutputHelper?.WriteLine(measured);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(3), measured);
    }
}
