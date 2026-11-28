extern alias engine;

using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using RuleStudio.Application.Graphs;
using RuleStudio.Domain;

namespace RuleStudio.Api.Tests.Persistence;

/// <summary>What Studio writes through EF is what the engine's PostgreSQL source serves, with the engine role.</summary>
public sealed class EngineLoaderTests(StudioDatabaseServer server)
{
    private const string Definition = "/api/v1/rulesets/loan";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_engine_serves_a_version_written_through_EF()
    {
        await using var database = await server.CreateDatabaseAsync();
        var graph = Entities.Graph();
        var built = ExpressionBuilder.Build(graph, _ => new ConditionDefinition(
            "all", Entities.Json("""[ { "field": "applicant.age", "operator": "gte", "value": 18 } ]""")));
        Assert.Empty(built.Problems);
        var expression = Entities.Json(built.Expression!.ToJsonString(ExpressionBuilder.SerializerOptions));
        await using (var context = database.CreateContext())
        {
            context.AddRange(Entities.RuleSet(), Entities.Version(expression, graph));
            await context.SaveChangesAsync(Ct);
        }

        await using var factory = new WebApplicationFactory<engine::Program>();
        await using var host = factory.WithWebHostBuilder(builder => builder
            .UseSetting("RulesEngine:RuleSetSource", "Postgres")
            .UseSetting("ConnectionStrings:RulesEngine", database.ConnectionString(StudioDatabase.Engine)));
        using var client = host.CreateClient();
        await EventuallyAsync(client, "/health/ready", HttpStatusCode.OK);

        var definition = Entities.Json(await client.GetStringAsync(new Uri(Definition, UriKind.Relative), Ct));
        Assert.Equal(1, definition.GetProperty("version").GetInt32());
        // The mode comes from the version row, not from the graph.
        Assert.Equal("ShortCircuit", definition.GetProperty("evaluationMode").GetString());
        Assert.Equal("loan-application", definition.GetProperty("contextSchema").GetString());
        Assert.Equal("Can the applicant get a loan?", definition.GetProperty("description").GetString());
        Assert.True(JsonElement.DeepEquals(expression, definition.GetProperty("expression")));

        using var request = new StringContent(
            """
            { "ruleSetId": "loan", "options": { "includeTrace": true },
              "context": { "applicant": { "age": 34, "countryCode": "FR", "isBlacklisted": false }, "amount": 1 } }
            """,
            Encoding.UTF8,
            "application/json");
        using var response = await client.PostAsync(new Uri("/api/v1/evaluations", UriKind.Relative), request, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var evaluation = Entities.Json(await response.Content.ReadAsStringAsync(Ct));
        Assert.True(evaluation.GetProperty("decision").GetBoolean());
        Assert.Equal(
            ["n-and", "n-adult", "n-country"],
            evaluation.GetProperty("trace").EnumerateArray().Select(entry => entry.GetProperty("nodeId").GetString()));

        // Retiring through EF hides it again: the engine filters on the stored status name.
        await using (var context = database.CreateContext())
        {
            var version = await context.Versions.SingleAsync(Ct);
            version.Status = RuleSetVersionStatus.Retired;
            await context.SaveChangesAsync(Ct);
        }

        await database.ExecuteAsAsync(StudioDatabase.Studio, "select pg_notify('rules_changed', 'loan')");
        await EventuallyAsync(client, Definition, HttpStatusCode.NotFound);
    }

    private static async Task EventuallyAsync(HttpClient client, string path, HttpStatusCode expected)
    {
        var started = Stopwatch.StartNew();
        while (true)
        {
            using var response = await client.GetAsync(new Uri(path, UriKind.Relative), Ct);
            if (response.StatusCode == expected)
            {
                return;
            }

            Assert.True(
                started.Elapsed < TimeSpan.FromSeconds(30), $"{path} still answers {(int)response.StatusCode}.");
            await Task.Delay(50, Ct);
        }
    }
}
