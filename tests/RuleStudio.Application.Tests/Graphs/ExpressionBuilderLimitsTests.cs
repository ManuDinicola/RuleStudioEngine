using System.Text.Json;
using RuleStudio.Application.Graphs;
using RuleStudio.Domain;
using static RuleStudio.Application.Tests.Graphs.TestGraphs;

namespace RuleStudio.Application.Tests.Graphs;

// What Build returns must be writable; what it cannot convert safely is a problem, never an exception.
public sealed class ExpressionBuilderLimitsTests
{
    private static readonly ConditionRef DeepRef = new("deep.condition", 1);

    [Fact]
    public void The_serializer_options_are_read_only_web_options_with_depth_256()
    {
        var options = ExpressionBuilder.SerializerOptions;

        Assert.True(options.IsReadOnly);
        Assert.Equal(256, options.MaxDepth);
        Assert.Equal(JsonNamingPolicy.CamelCase, options.PropertyNamingPolicy);
    }

    [Fact]
    public void An_expression_of_100_levels_with_deepest_content_serializes_and_reads_back_at_depth_256()
    {
        // decision <- 98 NOT gates <- AND (level 99) <- a rule with 32-level parameters and a condition with
        // 32-level clauses (level 100).
        var nodes = new List<GraphNode> { Decision() };
        var edges = new List<GraphEdge>();
        var target = CanvasGraph.DecisionNodeId;
        for (var i = 0; i < 98; i++)
        {
            nodes.Add(Gate($"n{i}", GateOperators.Not));
            edges.Add(Edge($"n{i}", target, 10));
            target = $"n{i}";
        }

        nodes.Add(Gate("and", GateOperators.And));
        edges.Add(Edge("and", target, 10));
        nodes.Add(Rule("rule") with { Parameters = Parse(ExpressionImporterInputTests.Nested(32)) });
        nodes.Add(Condition("cond", DeepRef.Id, DeepRef.Version));
        edges.Add(Edge("rule", "and", 10));
        edges.Add(Edge("cond", "and", 20));
        var clauses = Parse("[" + ExpressionImporterInputTests.Nested(31) + "]");

        var result = ExpressionBuilder.Build(Graph(nodes, edges), r => r == DeepRef ? new ConditionDefinition("all", clauses) : null);

        Assert.Empty(result.Problems);
        var alone = JsonSerializer.Serialize(result.Expression, ExpressionBuilder.SerializerOptions);
        var inBody = JsonSerializer.Serialize(new { contextSchema = "s", expression = result.Expression }, ExpressionBuilder.SerializerOptions);
        foreach (var json in new[] { alone, inBody, result.Expression!.ToJsonString() })
        {
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = ExpressionBuilder.MaxJsonDepth });
            Assert.Equal(JsonValueKind.Object, document.RootElement.ValueKind);
        }
    }

    [Theory]
    [InlineData(99, true)]
    [InlineData(100, false)]
    [InlineData(998, false)]
    public void An_expression_has_at_most_100_levels(int gates, bool accepted)
    {
        var result = ExpressionBuilder.Build(StructuralValidatorTests.Chain(gates), Adult);

        if (accepted)
        {
            Assert.Empty(result.Problems);
            Assert.NotNull(result.Expression);
        }
        else
        {
            Assert.Null(result.Expression);
            Assert.Equal(
                new Problem(ProblemCodes.LimitsExceeded, ProblemSeverities.Error, gates == 100 ? "leaf" : "n100", "The expression is deeper than 100 levels."),
                Assert.Single(result.Problems));
        }
    }

    [Theory]
    [InlineData("all", @"[ { ""a"": 1, ""a"": 2 } ]", "clauses has the member 'a' twice")]
    [InlineData("all", @"[ ""\ud800"" ]", "clauses contains an unpaired surrogate or U+0000")]
    [InlineData("all", @"{ ""a"": 1 }", "clauses are not an array")]
    [InlineData("lone surrogate", "[]", "match contains an unpaired surrogate or U+0000")]
    [InlineData("all", "deep", "clauses must not be nested more than 32 levels")]
    public void A_stored_definition_that_cannot_be_copied_is_a_problem(string match, string clauses, string message)
    {
        var json = clauses == "deep" ? "[" + ExpressionImporterInputTests.Nested(70) + "]" : clauses;
        var graph = Graph([Decision(), Condition("c", DeepRef.Id, DeepRef.Version)], [Edge("c", "decision")]);

        var result = ExpressionBuilder.Build(graph, _ => new ConditionDefinition(match == "lone surrogate" ? "\ud800" : match, Parse(json)));

        Assert.Null(result.Expression);
        Assert.Equal(
            new Problem(ProblemCodes.DefinitionInvalid, ProblemSeverities.Error, "c", $"Condition 'deep.condition' version 1 cannot be used: its {message}."),
            Assert.Single(result.Problems));
    }

    [Fact]
    public void Deep_parameters_are_a_shape_problem()
    {
        var graph = Graph([Decision(), Rule("r") with { Parameters = Parse(ExpressionImporterInputTests.Nested(70)) }], [Edge("r", "decision")]);

        var result = ExpressionBuilder.Build(graph, Adult);

        Assert.Null(result.Expression);
        Assert.Equal("nodes[1].parameters: must not be nested more than 32 levels", Assert.Single(result.Problems).Message);
    }

    private static JsonElement Parse(string json)
    {
        using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 1000 });
        return document.RootElement.Clone();
    }
}
