using System.Text.Json;
using RuleStudio.Application.Graphs;
using RuleStudio.Domain;
using static RuleStudio.Application.Tests.Graphs.TestGraphs;

namespace RuleStudio.Application.Tests.Graphs;

// Text and content that would break copying, writing or storing the graph.
public sealed class GraphShapeCheckInputTests
{
    private const string Bad = "contains an unpaired surrogate or U+0000";

    // xUnit serializes theory data, which mangles lone surrogates, so the cases are picked by name.
    public static TheoryData<string> BadTexts => ["lone high surrogate", "lone low surrogate", "U+0000"];

    [Theory]
    [MemberData(nameof(BadTexts))]
    public void Bad_text_in_members_is_reported(string because)
    {
        var text = Text(because);
        var graph = Graph([Decision(), Rule("r", text)], [Edge("r", "decision")]) with { ContextSchema = text };

        var problems = GraphShapeCheck.Check(graph).Select(p => p.Message).ToList();

        Assert.True(problems.SequenceEqual([$"contextSchema: {Bad}", $"nodes[1].rule: {Bad}"]), because);
    }

    [Theory]
    [MemberData(nameof(BadTexts))]
    public void Bad_text_in_ids_and_types_is_reported(string because)
    {
        var text = Text(because);
        var graph = Graph([Decision(), Rule("n" + text), Rule("q") with { Type = text }], [new GraphEdge("e" + text, "q", "decision", null)]);

        var problems = GraphShapeCheck.Check(graph).Select(p => p.Message).ToList();

        Assert.True(
            problems.SequenceEqual([
                "nodes[1].id: must be 1 to 64 characters and not blank",
                $"nodes[2].type: {Bad}",
                "edges[0].id: must be 1 to 64 characters and not blank",
            ]),
            because + ": " + string.Join(" | ", problems));
    }

    [Theory]
    [InlineData(@"{ ""a"": ""\ud800"" }", Bad)]
    [InlineData(@"{ ""\ud800"": 1 }", Bad)]
    [InlineData(@"{ ""a"": [ ""\u0000"" ] }", Bad)]
    [InlineData(@"{ ""a"": 1, ""a"": 2 }", "has the member 'a' twice")]
    [InlineData(@"{ ""b"": { ""a"": 1, ""a"": 1 } }", "has the member 'a' twice")]
    public void Bad_parameters_are_reported(string parameters, string message)
    {
        var graph = Graph([Decision(), Rule("r") with { Parameters = Parse(parameters) }], [Edge("r", "decision")]);

        Assert.Equal($"nodes[1].parameters: {message}", Assert.Single(GraphShapeCheck.Check(graph)).Message);
    }

    [Theory]
    [InlineData(32, true)]
    [InlineData(33, false)]
    [InlineData(500, false)]
    public void Parameters_nest_at_most_32_levels(int depth, bool accepted)
    {
        var graph = Graph([Decision(), Rule("r") with { Parameters = Parse(ExpressionImporterInputTests.Nested(depth)) }], [Edge("r", "decision")]);

        var problems = GraphShapeCheck.Check(graph);

        if (accepted)
        {
            Assert.Empty(problems);
        }
        else
        {
            Assert.Equal("nodes[1].parameters: must not be nested more than 32 levels", Assert.Single(problems).Message);
        }
    }

    [Fact]
    public void At_most_100_problems_are_reported()
    {
        var nodes = Enumerable.Range(0, 1000).Select(_ => (GraphNode)null!).ToList();

        Assert.Equal(GraphShapeCheck.MaxProblems, GraphShapeCheck.Check(Graph(nodes, [])).Count);
    }

    [Fact]
    public void Echoed_values_are_truncated_and_made_safe()
    {
        var graph = Graph([Decision(), Rule("r") with { Type = new string('t', 5000) }, Gate("g", "\u0001op")], []);

        var problems = GraphShapeCheck.Check(graph).Select(p => p.Message).ToList();

        Assert.Contains($"nodes[1].type: '{new string('t', 64)}…' is not a node type", problems);
        Assert.Contains("nodes[2].operator: '�op' is not a gate operator", problems);
    }

    [Theory]
    [MemberData(nameof(BadTexts))]
    public void Bad_text_in_members_the_type_does_not_use_is_reported(string because)
    {
        var text = Text(because);
        var graph = Graph(
            [
                Decision() with { Operator = text },
                Gate("g", GateOperators.And) with { Rule = text, Condition = new ConditionRef(text, 1), Parameters = Parse(@"{ ""a"": ""\ud800"" }") },
                Rule("r") with { Operator = text },
                Condition("c") with { Rule = text },
            ],
            [Edge("g", "decision")]);

        var problems = GraphShapeCheck.Check(graph).Select(p => p.Message).ToList();

        Assert.True(
            problems.SequenceEqual([
                $"nodes[0].operator: {Bad}",
                $"nodes[1].rule: {Bad}",
                $"nodes[1].condition.id: {Bad}",
                $"nodes[1].parameters: {Bad}",
                $"nodes[2].operator: {Bad}",
                $"nodes[3].rule: {Bad}",
            ]),
            because + ": " + string.Join(" | ", problems));
    }

    [Fact]
    public void Content_of_unused_parameters_is_checked()
    {
        var graph = Graph(
            [
                Decision(),
                Condition("c") with { Parameters = Parse(ExpressionImporterInputTests.Nested(33)) },
                Gate("g", GateOperators.Or) with { Parameters = Parse(@"{ ""a"": 1, ""a"": 2 }") },
            ],
            []);

        Assert.Equal(
            ["nodes[1].parameters: must not be nested more than 32 levels", "nodes[2].parameters: has the member 'a' twice"],
            GraphShapeCheck.Check(graph).Select(p => p.Message));
    }

    [Fact]
    public void Clean_unused_members_are_accepted_and_the_graph_serializes()
    {
        var graph = Graph(
            [Decision(), Gate("g", GateOperators.And) with { Rule = "x", Condition = new ConditionRef("Y y", 0), Parameters = Parse("[1]") }],
            []);

        Assert.Empty(GraphShapeCheck.Check(graph));
        Assert.NotEmpty(JsonSerializer.Serialize(graph, JsonSerializerOptions.Web));
    }

    [Fact]
    public void Node_ids_on_problems_are_at_most_64_characters()
    {
        var id = new string('i', 64);
        var graph = Graph([Decision(), Gate(id, "nand"), Gate(id + "x", "nand")], []);

        Assert.Equal(
            [(id, "nodes[1].operator: 'nand' is not a gate operator"), (null, "nodes[2].id: must be 1 to 64 characters and not blank"), (null, "nodes[2].operator: 'nand' is not a gate operator")],
            GraphShapeCheck.Check(graph).Select(p => (p.NodeId, p.Message)));
    }

    private static string Text(string name) => name switch
    {
        "lone high surrogate" => "\ud800",
        "lone low surrogate" => "a\udc00",
        _ => "a\0b",
    };

    private static JsonElement Parse(string json)
    {
        using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 1000 });
        return document.RootElement.Clone();
    }
}
