using System.Text.Json.Nodes;
using RuleStudio.Application.Graphs;
using RuleStudio.Domain;
using static RuleStudio.Application.Tests.Graphs.TestGraphs;

namespace RuleStudio.Application.Tests.Graphs;

public sealed class ExpressionBuilderTests
{
    [Fact]
    public void The_spec_example_becomes_the_spec_expression()
    {
        var result = ExpressionBuilder.Build(Spec(), Adult);

        Assert.Empty(result.Problems);
        AssertJson(SpecExpression, result.Expression);
    }

    [Fact]
    public void Children_follow_the_edge_order_and_orders_are_rewritten()
    {
        var graph = Graph(
            [Decision(), Gate("g", GateOperators.Or), Rule("a", "rule.a"), Rule("b", "rule.b"), Rule("c", "rule.c"), Rule("d", "rule.d")],
            [Edge("g", "decision", 5), Edge("a", "g", 70), Edge("b", "g", -3), Edge("c", "g"), Edge("d", "g", 70)]);

        var result = ExpressionBuilder.Build(graph, Adult);

        // Ascending order; ties and missing orders keep the order of the edge list, a missing order goes last.
        AssertJson("""
            {
              "id": "g", "kind": "or",
              "children": [
                { "id": "b", "kind": "rule", "order": 10, "rule": "rule.b" },
                { "id": "a", "kind": "rule", "order": 20, "rule": "rule.a" },
                { "id": "d", "kind": "rule", "order": 30, "rule": "rule.d" },
                { "id": "c", "kind": "rule", "order": 40, "rule": "rule.c" }
              ]
            }
            """, result.Expression);
    }

    [Fact]
    public void Detached_nodes_are_skipped()
    {
        var spec = Spec();
        var graph = spec with
        {
            Nodes = [.. spec.Nodes, Gate("n-loose", GateOperators.And), Condition("n-other", "other.condition", 9), Rule("n-lone")],
            Edges = [.. spec.Edges, Edge("n-lone", "n-loose", 10)],
        };

        var result = ExpressionBuilder.Build(graph, Adult);

        Assert.Empty(result.Problems);
        AssertJson(SpecExpression, result.Expression);
    }

    [Fact]
    public void A_single_rule_is_the_root()
    {
        var graph = Graph([Decision(), Rule("r")], [Edge("r", "decision")]);

        AssertJson("""{ "id": "r", "kind": "rule", "rule": "loan.has-guarantor" }""", ExpressionBuilder.Build(graph, Adult).Expression);
    }

    [Fact]
    public void A_missing_condition_version_is_a_problem()
    {
        var graph = Graph(
            [Decision(), Gate("g", GateOperators.And), Condition("c1"), Condition("c2", "applicant.is-adult", 3)],
            [Edge("g", "decision"), Edge("c1", "g", 10), Edge("c2", "g", 20)]);

        var result = ExpressionBuilder.Build(graph, Adult);

        Assert.Null(result.Expression);
        var problem = Assert.Single(result.Problems);
        Assert.Equal(
            new Problem(ProblemCodes.ConditionUnknown, ProblemSeverities.Error, "c2", "Condition 'applicant.is-adult' has no version 3."),
            problem);
    }

    [Fact]
    public void A_condition_is_looked_up_once_per_node()
    {
        var lookups = new List<ConditionRef>();
        var graph = Graph(
            [Decision(), Gate("g", GateOperators.Or), Condition("c1"), Condition("c2")],
            [Edge("g", "decision"), Edge("c1", "g", 10), Edge("c2", "g", 20)]);

        ExpressionBuilder.Build(graph, r => { lookups.Add(r); return Adult(r); });

        Assert.Equal([AdultRef, AdultRef], lookups);
    }

    [Fact]
    public void Structural_errors_in_the_tree_block_the_build()
    {
        var graph = Graph([Decision(), Gate("g", GateOperators.And), Rule("r")], [Edge("g", "decision"), Edge("r", "g", 10)]);

        var result = ExpressionBuilder.Build(graph, Adult);

        Assert.Null(result.Expression);
        Assert.Equal(ProblemCodes.GateMinInputs, Assert.Single(result.Problems).Code);
    }

    [Fact]
    public void Structural_errors_in_detached_nodes_do_not_block_the_build()
    {
        var spec = Spec();
        var graph = spec with
        {
            Nodes = [.. spec.Nodes, Gate("n-x", GateOperators.Not), Gate("n-y", GateOperators.Not), Gate("n-half", GateOperators.Xor)],
            Edges = [.. spec.Edges, Edge("n-x", "n-y", 10), Edge("n-y", "n-x", 10)],
        };

        var result = ExpressionBuilder.Build(graph, Adult);

        Assert.Empty(result.Problems);
        AssertJson(SpecExpression, result.Expression);
    }

    [Fact]
    public void An_empty_graph_cannot_be_built()
    {
        var result = ExpressionBuilder.Build(CanvasGraph.Empty("loan-application"), Adult);

        Assert.Null(result.Expression);
        Assert.Equal(ProblemCodes.DecisionNoInput, Assert.Single(result.Problems).Code);
    }

    [Fact]
    public void A_malformed_graph_cannot_be_built()
    {
        var result = ExpressionBuilder.Build(Graph([Decision(), Gate("g", "nand")], [Edge("g", "decision")]), Adult);

        Assert.Null(result.Expression);
        Assert.Equal("nodes[1].operator: 'nand' is not a gate operator", Assert.Single(result.Problems).Message);
    }

    [Fact]
    public void A_cyclic_graph_cannot_be_built()
    {
        var graph = Graph(
            [Decision(), Gate("a", GateOperators.And), Gate("b", GateOperators.Not), Rule("r")],
            [Edge("a", "decision"), Edge("b", "a", 10), Edge("r", "a", 20), new GraphEdge("e-back", "a", "b", 10)]);

        var result = ExpressionBuilder.Build(graph, Adult);

        Assert.Null(result.Expression);
        Assert.Contains(result.Problems, p => p.Code == ProblemCodes.GraphCycle);
    }

    [Fact]
    public void Each_build_returns_a_new_tree()
    {
        var first = ExpressionBuilder.Build(Spec(), Adult).Expression!;
        first["children"]!.AsArray()[0]!["condition"]!["clauses"]!.AsArray().Clear();

        AssertJson(SpecExpression, ExpressionBuilder.Build(Spec(), Adult).Expression);
    }

    [Fact]
    public void A_deep_chain_is_built_without_recursion_limits()
    {
        var result = ExpressionBuilder.Build(StructuralValidatorTests.Chain(998), Adult);

        Assert.Empty(result.Problems);
        var depth = 0;
        for (var node = result.Expression; node is not null; node = node["children"]?.AsArray()[0])
        {
            depth++;
        }

        Assert.Equal(999, depth);
    }

    private static void AssertJson(string expected, JsonNode? actual)
    {
        Assert.NotNull(actual);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(expected), actual), actual.ToJsonString());
    }
}
