using RulesEngine.Domain;

namespace RulesEngine.Domain.Tests;

public sealed class NodeIdTests
{
    [Theory]
    [InlineData(EvaluationMode.Full)]
    [InlineData(EvaluationMode.ShortCircuit)]
    public async Task Every_trace_entry_carries_the_id_of_its_node_skipped_ones_included(EvaluationMode mode)
    {
        // The 'and' is decided by its first child, so in short-circuit mode the rest is skipped.
        var root = Tree.And(
            0,
            Tree.Rule(10, "a") with { Id = "n-a" },
            Tree.Or(20, Tree.Rule(10, "b") with { Id = "n-b" }, Tree.Rule(20, "c")) with { Id = "n-or" })
            with
        { Id = "n-root" };

        var result = await new ExpressionEvaluator().EvaluateAsync(
            root, mode, new SpyRuleInvoker(), TestContext.Current.CancellationToken);

        Assert.Equal(["n-root", "n-a", "n-or", "n-b", null], result.Trace.Select(entry => entry.NodeId));
        if (mode == EvaluationMode.ShortCircuit)
        {
            Assert.All(result.Trace.Skip(2), entry => Assert.Equal(TraceResult.Skipped, entry.Result));
        }
    }

    [Theory]
    [InlineData("n-broken")]
    [InlineData(null)]
    public async Task A_failure_carries_the_id_of_the_failing_node(string? id)
    {
        var root = Tree.And(0, Tree.Rule(10, "a") with { Id = "n-a" }, Tree.Rule(20, "b") with { Id = id })
            with
        { Id = "n-root" };
        var spy = new SpyRuleInvoker
        {
            Behaviour = rule => rule.RuleId == "b" ? throw new InvalidOperationException() : RuleOutcome.Satisfied(),
        };

        var thrown = await Assert.ThrowsAsync<RuleFailedException>(async () => await Evaluate.Full(root, spy));

        Assert.Equal(id, thrown.NodeId);
    }
}
