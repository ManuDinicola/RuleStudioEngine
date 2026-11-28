using System.Diagnostics;
using System.Globalization;
using RuleStudio.Api.Tests.Persistence;
using RuleStudio.Domain;
using static RuleStudio.Api.Tests.Validation.CheckFixtures;

namespace RuleStudio.Api.Tests.Validation;

public sealed class ValidatePerformanceTests(StudioDatabaseServer server)
{
    private const int Samples = 50;
    private const int WarmUps = 5;

    // The decision, one gate and the rules: the 200 nodes of the canvas target (SPEC 2 section 13).
    private const int Rules = 198;

    // The target is 300 ms. A shared build machine running other tests gets a generous margin over it.
    private static readonly TimeSpan Limit = TimeSpan.FromMilliseconds(1500);

    // The whole round trip but the network: Studio, its database and the real engine, in memory.
    [Fact]
    public async Task Validating_a_200_node_graph_meets_the_p95_target()
    {
        await using var host = await HostAsync(server);
        using var viewer = await host.ViewerAsync();
        var graph = Entities.Text(Large());
        for (var i = 0; i < WarmUps; i++)
        {
            await PostOkAsync(viewer, Validate, graph);
        }

        var times = new List<TimeSpan>(Samples);
        for (var i = 0; i < Samples; i++)
        {
            var watch = Stopwatch.StartNew();
            var answer = await PostOkAsync(viewer, Validate, graph);
            times.Add(watch.Elapsed);
            Assert.Equal(["no-test-cases/warning/"], Summaries(answer));
        }

        times.Sort();
        var p95 = times[(int)Math.Ceiling(Samples * 0.95) - 1];
        var measured = string.Create(
            CultureInfo.InvariantCulture,
            $"Validate: median {times[Samples / 2].TotalMilliseconds:F0} ms, p95 {p95.TotalMilliseconds:F0} ms.");
        TestContext.Current.TestOutputHelper?.WriteLine(measured);
        Assert.True(p95 < Limit, measured);
    }

    private static CanvasGraph Large()
    {
        var rules = Enumerable.Range(1, Rules).ToList();
        return new CanvasGraph(
            CanvasGraph.CurrentSchemaVersion,
            "loan-application",
            EvaluationModes.ShortCircuit,
            [
                new("decision", GraphNodeTypes.Decision, new(0, 0), null, null, null, null),
                new("n-or", GraphNodeTypes.Gate, new(0, 0), GateOperators.Or, null, null, null),
                .. rules.Select(i => new GraphNode(
                    $"n-{i}", GraphNodeTypes.CodeRule, new(0, i), null, null, "loan.has-guarantor", null)),
            ],
            [
                new("e-or", "n-or", "decision", null),
                .. rules.Select(i => new GraphEdge($"e-{i}", $"n-{i}", "n-or", i)),
            ]);
    }
}
