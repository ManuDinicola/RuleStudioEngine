using System.Text.Json;
using System.Text.Json.Nodes;
using RuleStudio.Application.Graphs;
using RuleStudio.Domain;
using static RuleStudio.Application.Tests.Graphs.TestGraphs;

namespace RuleStudio.Application.Tests.Graphs;

public sealed class GraphShapeCheckTests
{
    [Fact]
    public void The_spec_example_is_well_formed() => Assert.Empty(GraphShapeCheck.Check(Spec()));

    [Fact]
    public void An_empty_graph_is_well_formed() => Assert.Empty(GraphShapeCheck.Check(CanvasGraph.Empty("loan-application")));

    [Fact]
    public void A_half_built_graph_is_well_formed()
    {
        var graph = Graph([Decision(), Gate("g", GateOperators.Xor), Rule("r")], [Edge("g", "r")]);

        Assert.Empty(GraphShapeCheck.Check(graph));
    }

    [Theory]
    // Graph members.
    [InlineData("""$.schemaVersion""", "2", "schemaVersion: 2 is not supported; use 1")]
    [InlineData("""$.schemaVersion""", "\"7\"", "schemaVersion: 7 is not supported; use 1")]
    [InlineData("""$.schemaVersion""", "-", "schemaVersion: 0 is not supported; use 1")]
    [InlineData("""$.contextSchema""", "null", "contextSchema: is required")]
    [InlineData("""$.contextSchema""", "-", "contextSchema: is required")]
    [InlineData("""$.contextSchema""", "\" \"", "contextSchema: is required")]
    [InlineData("""$.evaluationMode""", "null", "evaluationMode: must be 'ShortCircuit' or 'Full'")]
    [InlineData("""$.evaluationMode""", "-", "evaluationMode: must be 'ShortCircuit' or 'Full'")]
    [InlineData("""$.evaluationMode""", "\"full\"", "evaluationMode: must be 'ShortCircuit' or 'Full'")]
    [InlineData("""$.nodes""", "null", "nodes: is required")]
    [InlineData("""$.nodes""", "-", "nodes: is required")]
    [InlineData("""$.edges""", "null", "edges: is required")]
    [InlineData("""$.edges""", "-", "edges: is required")]
    // Nodes.
    [InlineData("""$.nodes[1]""", "null", "nodes[1]: is required")]
    [InlineData("""$.nodes[1].id""", "null", "nodes[1].id: must be 1 to 64 characters and not blank")]
    [InlineData("""$.nodes[1].id""", "\"\"", "nodes[1].id: must be 1 to 64 characters and not blank")]
    [InlineData("""$.nodes[1].id""", "\"  \"", "nodes[1].id: must be 1 to 64 characters and not blank")]
    [InlineData("""$.nodes[1].id""", "\"n-xxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxx\"", "nodes[1].id: must be 1 to 64 characters and not blank")]
    [InlineData("""$.nodes[2].id""", "\"n-and\"", "nodes[2].id: 'n-and' is used by another node")]
    [InlineData("""$.nodes[1].type""", "null", "nodes[1].type: is required")]
    [InlineData("""$.nodes[1].type""", "\"Gate\"", "nodes[1].type: 'Gate' is not a node type")]
    [InlineData("""$.nodes[1].type""", "\"decision\"", "nodes: a graph needs exactly one decision node but this one has 2")]
    [InlineData("""$.nodes[0].type""", "\"gate\"", "nodes: a graph needs exactly one decision node but this one has 0")]
    [InlineData("""$.nodes[0].id""", "\"start\"", "nodes[0].id: the decision node must have the id 'decision'")]
    [InlineData("""$.nodes[1].position""", "null", "nodes[1].position: is required")]
    [InlineData("""$.nodes[1].position""", "-", "nodes[1].position: is required")]
    [InlineData("""$.nodes[1].operator""", "null", "nodes[1].operator: is required")]
    [InlineData("""$.nodes[1].operator""", "\"nand\"", "nodes[1].operator: 'nand' is not a gate operator")]
    [InlineData("""$.nodes[2].condition""", "null", "nodes[2].condition: is required")]
    [InlineData("""$.nodes[2].condition.id""", "null", "nodes[2].condition.id: is required")]
    [InlineData("""$.nodes[2].condition.id""", "\"Is Adult\"", "nodes[2].condition.id: 'Is Adult' is not a valid condition id")]
    [InlineData("""$.nodes[2].condition.version""", "0", "nodes[2].condition.version: must be 1 or more")]
    [InlineData("""$.nodes[2].condition.version""", "-", "nodes[2].condition.version: must be 1 or more")]
    [InlineData("""$.nodes[4].rule""", "null", "nodes[4].rule: is required")]
    [InlineData("""$.nodes[4].rule""", "\" \"", "nodes[4].rule: is required")]
    [InlineData("""$.nodes[4].parameters""", "[1]", "nodes[4].parameters: must be a JSON object")]
    [InlineData("""$.nodes[4].parameters""", "\"x\"", "nodes[4].parameters: must be a JSON object")]
    // Edges.
    [InlineData("""$.edges[1]""", "null", "edges[1]: is required")]
    [InlineData("""$.edges[1].id""", "null", "edges[1].id: must be 1 to 64 characters and not blank")]
    [InlineData("""$.edges[1].id""", "\"e1\"", "edges[1].id: 'e1' is used by another edge")]
    [InlineData("""$.edges[1].source""", "null", "edges[1].source: is required")]
    [InlineData("""$.edges[1].source""", "\"n-ghost\"", "edges[1].source: no node has the id 'n-ghost'")]
    [InlineData("""$.edges[1].target""", "-", "edges[1].target: is required")]
    [InlineData("""$.edges[1].target""", "\"n-ghost\"", "edges[1].target: no node has the id 'n-ghost'")]
    public void Malformed_json_is_reported(string path, string value, string message)
    {
        var problems = GraphShapeCheck.Check(Parse(Change(SpecExample, path, value)));

        var problem = Assert.Single(problems, p => p.Message == message);
        Assert.Equal(ProblemCodes.DefinitionInvalid, problem.Code);
        Assert.Equal(ProblemSeverities.Error, problem.Severity);
    }

    [Fact]
    public void Problems_about_a_node_carry_its_id()
    {
        var problems = GraphShapeCheck.Check(Parse(Change(SpecExample, "$.nodes[1].operator", "\"nand\"")));

        Assert.Equal("n-and", Assert.Single(problems).NodeId);
    }

    [Fact]
    public void Every_problem_is_reported_together()
    {
        var json = Change(Change(Change(SpecExample, "$.schemaVersion", "3"), "$.nodes[1].operator", "\"nand\""), "$.edges[0].id", "\"\"");

        var problems = GraphShapeCheck.Check(Parse(json));

        Assert.Equal(3, problems.Count);
    }

    [Fact]
    public void Unknown_members_are_ignored() =>
        Assert.Empty(GraphShapeCheck.Check(Parse(Change(SpecExample, "$.nodes[1].colour", "\"red\""))));

    [Fact]
    public void Positions_must_be_finite()
    {
        var graph = Graph([Decision() with { Position = new GraphPosition(double.NaN, 0) }], []);

        Assert.Equal("nodes[0].position: x and y must be finite numbers", Assert.Single(GraphShapeCheck.Check(graph)).Message);
    }

    [Fact]
    public void Parameters_must_hold_a_value()
    {
        var graph = Graph([Decision(), Rule("r") with { Parameters = default(JsonElement) }], []);

        Assert.Equal("nodes[1].parameters: must be a JSON object", Assert.Single(GraphShapeCheck.Check(graph)).Message);
    }

    [Theory]
    [InlineData(1000, 0, true)]
    [InlineData(1001, 0, false)]
    [InlineData(1, 1000, true)]
    [InlineData(1, 1001, false)]
    public void A_graph_has_at_most_1000_nodes_and_1000_edges(int nodeCount, int edgeCount, bool accepted)
    {
        var nodes = new List<GraphNode> { Decision() };
        nodes.AddRange(Enumerable.Range(1, nodeCount - 1).Select(i => Rule($"n-{i}")));
        var edges = Enumerable.Range(1, edgeCount).Select(i => new GraphEdge($"e-{i}", "decision", "decision", null)).ToList();

        var problems = GraphShapeCheck.Check(Graph(nodes, edges));

        if (accepted)
        {
            Assert.Empty(problems);
        }
        else
        {
            var expected = nodeCount > 1000
                ? $"nodes: a graph has at most 1000 nodes but this one has {nodeCount}"
                : $"edges: a graph has at most 1000 edges but this one has {edgeCount}";
            Assert.Equal(expected, Assert.Single(problems).Message);
        }
    }

    [Fact]
    public void A_graph_of_ten_thousand_nodes_is_rejected_at_once()
    {
        var nodes = Enumerable.Range(0, 10_000).Select(i => Rule($"n-{i}")).ToList();

        var problem = Assert.Single(GraphShapeCheck.Check(Graph(nodes, [])));

        Assert.Equal("nodes: a graph has at most 1000 nodes but this one has 10000", problem.Message);
    }

    // Replaces the member at a simple JSON path ("$.a[1].b") with a JSON value, or removes it when the value is "-".
    private static string Change(string json, string path, string value)
    {
        var root = JsonNode.Parse(json)!;
        var segments = path[2..].Replace("[", ".[", StringComparison.Ordinal).Split('.');
        var parent = root;
        foreach (var segment in segments[..^1])
        {
            parent = Child(parent, segment);
        }

        var last = segments[^1];
        if (last.StartsWith('['))
        {
            parent.AsArray()[Index(last)] = value == "-" ? null : JsonNode.Parse(value);
        }
        else if (value == "-")
        {
            parent.AsObject().Remove(last);
        }
        else
        {
            parent.AsObject()[last] = JsonNode.Parse(value);
        }

        return root.ToJsonString();
    }

    private static JsonNode Child(JsonNode node, string segment) =>
        segment.StartsWith('[') ? node.AsArray()[Index(segment)]! : node[segment]!;

    private static int Index(string segment) => int.Parse(segment[1..^1], System.Globalization.CultureInfo.InvariantCulture);
}
