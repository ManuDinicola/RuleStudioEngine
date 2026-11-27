using RulesEngine.Domain;

namespace RulesEngine.Domain.Tests;

public sealed class ShortCircuitTests
{
    [Theory]
    [InlineData(LogicalOperator.And, "FT", false)]
    [InlineData(LogicalOperator.Or, "TF", true)]
    public async Task And_stops_at_first_false_and_or_stops_at_first_true(
        LogicalOperator op, string values, bool expected)
    {
        var (root, spy) = Evaluate.Leaves(op, values);

        var result = await Evaluate.ShortCircuit(root, spy);

        Assert.Equal(expected, result.Decision);
        Assert.Equal(["a"], spy.InvokedIds);
        Assert.Equal(new TraceEntry("/20", "b", TraceResult.Skipped), result.Trace[^1]);
    }

    [Fact]
    public async Task Xor_stops_at_second_true()
    {
        var (root, spy) = Evaluate.Leaves(LogicalOperator.Xor, "TTF");

        var result = await Evaluate.ShortCircuit(root, spy);

        Assert.False(result.Decision);
        Assert.Equal(["a", "b"], spy.InvokedIds);
        Assert.Equal(new TraceEntry("/30", "c", TraceResult.Skipped), result.Trace[^1]);
    }

    [Theory]
    [InlineData("TFF")]
    [InlineData("FFT")]
    [InlineData("FFF")]
    public async Task Xor_does_not_stop_before_a_second_true(string values)
    {
        var (root, spy) = Evaluate.Leaves(LogicalOperator.Xor, values);

        await Evaluate.ShortCircuit(root, spy);

        Assert.Equal(["a", "b", "c"], spy.InvokedIds);
    }

    [Fact]
    public async Task Every_node_in_a_skipped_subtree_is_traced_as_skipped()
    {
        var root = Tree.And(
            0,
            Tree.Rule(10, "a"),
            Tree.Or(20, Tree.Rule(10, "b"), Tree.Not(20, Tree.Rule(10, "c"))),
            Tree.Rule(30, "d"));
        var spy = new SpyRuleInvoker();

        var result = await Evaluate.ShortCircuit(root, spy);

        Assert.Equal(["a"], spy.InvokedIds);
        Assert.Equal(
            [
                new TraceEntry("/", "and", TraceResult.NotSatisfied),
                new TraceEntry("/10", "a", TraceResult.NotSatisfied),
                new TraceEntry("/20", "or", TraceResult.Skipped),
                new TraceEntry("/20/10", "b", TraceResult.Skipped),
                new TraceEntry("/20/20", "not", TraceResult.Skipped),
                new TraceEntry("/20/20/10", "c", TraceResult.Skipped),
                new TraceEntry("/30", "d", TraceResult.Skipped),
            ],
            result.Trace);
    }

    [Fact]
    public async Task Full_and_short_circuit_give_the_same_decision()
    {
        Node[] trees =
        [
            Tree.And(0, Leaf(10, "a"), Tree.Or(20, Leaf(10, "b"), Tree.Xor(20, Leaf(10, "c"), Tree.Not(20, Leaf(10, "d"))))),
            Tree.Xor(0, Tree.Or(10, Leaf(10, "a"), Leaf(20, "b")), Tree.And(20, Leaf(10, "c"), Leaf(20, "d")), Tree.Not(30, Leaf(10, "a"))),
        ];

        string[] leafIds = ["a", "b", "c", "d"];

        foreach (var tree in trees)
        {
            for (var mask = 0; mask < 16; mask++)
            {
                string[] satisfied = [.. leafIds.Where((_, i) => (mask & (1 << i)) != 0)];

                var full = await Evaluate.Full(tree, new SpyRuleInvoker(satisfied));
                var shortCircuit = await Evaluate.ShortCircuit(tree, new SpyRuleInvoker(satisfied));

                Assert.Equal(full.Decision, shortCircuit.Decision);
                Assert.Equal(full.Trace.Select(e => e.Path), shortCircuit.Trace.Select(e => e.Path));
            }
        }

        static RuleNode Leaf(int order, string id) => Tree.Rule(order, id);
    }

    [Fact]
    public async Task Full_mode_skips_nothing()
    {
        var (root, spy) = Evaluate.Leaves(LogicalOperator.And, "FTF");

        var result = await Evaluate.Full(root, spy);

        Assert.Equal(["a", "b", "c"], spy.InvokedIds);
        Assert.DoesNotContain(result.Trace, e => e.Result == TraceResult.Skipped);
    }
}
