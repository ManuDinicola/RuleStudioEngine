using RuleStudio.Application.Graphs;
using RuleStudio.Domain;
using static RuleStudio.Application.Tests.Graphs.TestGraphs;

namespace RuleStudio.Application.Tests.Graphs;

public sealed class StructuralValidatorTests
{
    [Fact]
    public void The_spec_example_has_no_problems() => Assert.Empty(StructuralValidator.Validate(Spec()));

    [Fact]
    public void An_empty_graph_has_no_decision_input()
    {
        var problem = Assert.Single(StructuralValidator.Validate(CanvasGraph.Empty("loan-application")));

        Assert.Equal(new Problem(ProblemCodes.DecisionNoInput, ProblemSeverities.Error, "decision", "The decision has no input."), problem);
    }

    [Fact]
    public void A_decision_accepts_one_input()
    {
        var graph = Graph([Decision(), Rule("a"), Rule("b")], [Edge("a", "decision"), Edge("b", "decision")]);

        var problem = Assert.Single(StructuralValidator.Validate(graph));

        Assert.Equal(new Problem(ProblemCodes.DefinitionInvalid, ProblemSeverities.Error, "decision", "The decision has 2 inputs; it accepts exactly 1."), problem);
    }

    [Theory]
    [InlineData(GateOperators.And, 0, "AND has 0 inputs; it needs at least 2.")]
    [InlineData(GateOperators.Or, 1, "OR has 1 input; it needs at least 2.")]
    [InlineData(GateOperators.Xor, 1, "XOR has 1 input; it needs at least 2.")]
    public void Gates_need_two_inputs(string op, int inputs, string message)
    {
        var problem = Assert.Single(StructuralValidator.Validate(GateWithInputs(op, inputs)));

        Assert.Equal(new Problem(ProblemCodes.GateMinInputs, ProblemSeverities.Error, "g", message), problem);
    }

    [Theory]
    [InlineData(GateOperators.And, 2)]
    [InlineData(GateOperators.Or, 5)]
    [InlineData(GateOperators.Xor, 3)]
    [InlineData(GateOperators.Not, 1)]
    public void Gates_with_enough_inputs_are_fine(string op, int inputs) =>
        Assert.Empty(StructuralValidator.Validate(GateWithInputs(op, inputs)));

    [Theory]
    [InlineData(0, "NOT has 0 inputs; it needs exactly 1.")]
    [InlineData(2, "NOT has 2 inputs; it needs exactly 1.")]
    public void Not_needs_exactly_one_input(int inputs, string message)
    {
        var problem = Assert.Single(StructuralValidator.Validate(GateWithInputs(GateOperators.Not, inputs)));

        Assert.Equal(new Problem(ProblemCodes.NotSingleInput, ProblemSeverities.Error, "g", message), problem);
    }

    [Fact]
    public void Nodes_not_connected_to_the_decision_are_detached()
    {
        var graph = Graph(
            [Decision(), Rule("r"), Condition("c"), Gate("g", GateOperators.Or), Rule("a"), Rule("b")],
            [Edge("r", "decision"), Edge("a", "g", 10), Edge("b", "g", 20)]);

        var problems = StructuralValidator.Validate(graph);

        Assert.Equal(["c", "g", "a", "b"], problems.Select(p => p.NodeId));
        Assert.All(problems, p => Assert.Equal((ProblemCodes.NodeDetached, "The node is not connected to the decision."), (p.Code, p.Message)));
    }

    [Fact]
    public void A_node_has_at_most_one_output()
    {
        var graph = Graph(
            [Decision(), Gate("g", GateOperators.And), Rule("r"), Rule("s")],
            [Edge("g", "decision"), Edge("r", "g", 10), Edge("s", "g", 20), new GraphEdge("e-again", "r", "g", 30)]);

        var problem = Assert.Single(StructuralValidator.Validate(graph));

        Assert.Equal(new Problem(ProblemCodes.NodeMultipleOutputs, ProblemSeverities.Error, "r", "The node has 2 output edges; it may have 1."), problem);
    }

    [Fact]
    public void Cycles_are_reported()
    {
        var graph = Graph(
            [Decision(), Rule("r"), Gate("a", GateOperators.Not), Gate("b", GateOperators.Not)],
            [Edge("r", "decision"), Edge("a", "b", 10), Edge("b", "a", 10)]);

        var problems = StructuralValidator.Validate(graph);

        var cycle = Assert.Single(problems, p => p.Code == ProblemCodes.GraphCycle);
        Assert.Equal("The node is part of a cycle.", cycle.Message);
        Assert.True(cycle.NodeId is "a" or "b", cycle.NodeId);
        Assert.Equal(2, problems.Count(p => p.Code == ProblemCodes.NodeDetached));
    }

    [Fact]
    public void A_self_loop_is_a_cycle()
    {
        var graph = Graph([Decision(), Rule("r"), Gate("n", GateOperators.Not)], [Edge("r", "decision"), Edge("n", "n", 10)]);

        Assert.Contains(StructuralValidator.Validate(graph), p => p == new Problem(ProblemCodes.GraphCycle, ProblemSeverities.Error, "n", "The node is part of a cycle."));
    }

    [Theory]
    [InlineData(GraphNodeTypes.Condition, "Edge 'e-x-leaf' goes into a condition; a condition has no inputs.")]
    [InlineData(GraphNodeTypes.CodeRule, "Edge 'e-x-leaf' goes into a code rule; a code rule has no inputs.")]
    public void Edges_into_leaves_are_invalid(string type, string message)
    {
        var leaf = type == GraphNodeTypes.Condition ? Condition("leaf") : Rule("leaf");
        var graph = Graph([Decision(), leaf, Rule("x")], [Edge("leaf", "decision"), Edge("x", "leaf", 10)]);

        var problem = Assert.Single(StructuralValidator.Validate(graph));

        Assert.Equal(new Problem(ProblemCodes.DefinitionInvalid, ProblemSeverities.Error, "leaf", message), problem);
    }

    [Fact]
    public void Edges_out_of_the_decision_are_invalid()
    {
        var graph = Graph(
            [Decision(), Gate("g", GateOperators.And), Rule("r")],
            [Edge("g", "decision"), Edge("r", "g", 10), Edge("decision", "g", 20)]);

        var problems = StructuralValidator.Validate(graph);

        Assert.Contains(new Problem(ProblemCodes.DefinitionInvalid, ProblemSeverities.Error, "decision", "Edge 'e-decision-g' leaves the decision; the decision has no output."), problems);
    }

    [Fact]
    public void A_malformed_graph_reports_only_its_shape_problems()
    {
        var graph = Graph([Decision(), Gate("g", "nand")], [Edge("g", "ghost")]);

        var problems = StructuralValidator.Validate(graph);

        Assert.Equal(2, problems.Count);
        Assert.All(problems, p => Assert.Equal(ProblemCodes.DefinitionInvalid, p.Code));
    }

    [Fact]
    public void A_deep_chain_is_validated()
    {
        var problems = StructuralValidator.Validate(Chain(998));

        Assert.Empty(problems);
    }

    [Fact]
    public void A_large_cyclic_graph_terminates()
    {
        // A ring of 999 NOT gates, plus the decision with nothing connected.
        var nodes = new List<GraphNode> { Decision() };
        nodes.AddRange(Enumerable.Range(0, 999).Select(i => Gate($"n{i}", GateOperators.Not)));
        var edges = Enumerable.Range(0, 999).Select(i => Edge($"n{i}", $"n{(i + 1) % 999}", 10)).ToList();

        var problems = StructuralValidator.Validate(Graph(nodes, edges));

        Assert.Single(problems, p => p.Code == ProblemCodes.GraphCycle);
        Assert.Single(problems, p => p.Code == ProblemCodes.DecisionNoInput);
        Assert.Equal(999, problems.Count(p => p.Code == ProblemCodes.NodeDetached));
    }

    // decision <- not <- not <- ... <- rule, with the given number of NOT gates.
    internal static CanvasGraph Chain(int gates)
    {
        var nodes = new List<GraphNode> { Decision() };
        var edges = new List<GraphEdge>();
        var target = CanvasGraph.DecisionNodeId;
        for (var i = 0; i < gates; i++)
        {
            nodes.Add(Gate($"n{i}", GateOperators.Not));
            edges.Add(Edge($"n{i}", target, target == CanvasGraph.DecisionNodeId ? null : 10));
            target = $"n{i}";
        }

        nodes.Add(Rule("leaf"));
        edges.Add(Edge("leaf", target, 10));
        return Graph(nodes, edges);
    }

    private static CanvasGraph GateWithInputs(string op, int inputs)
    {
        var nodes = new List<GraphNode> { Decision(), Gate("g", op) };
        var edges = new List<GraphEdge> { Edge("g", "decision") };
        for (var i = 0; i < inputs; i++)
        {
            nodes.Add(Rule($"r{i}"));
            edges.Add(Edge($"r{i}", "g", (i + 1) * 10));
        }

        return Graph(nodes, edges);
    }
}
