using RulesEngine.Domain;

namespace RulesEngine.Domain.Tests;

public sealed class ConditionNodeTests
{
    [Theory]
    [InlineData(true, TraceResult.Satisfied)]
    [InlineData(false, TraceResult.NotSatisfied)]
    public async Task A_condition_is_traced_by_id_and_version_with_its_reason(bool satisfied, TraceResult expected)
    {
        var root = Condition(0, "applicant.is-adult", 2, new RuleOutcome(satisfied, "the reason")) with
        {
            Id = "n-adult",
        };

        var result = await Evaluate.Full(root, new SpyRuleInvoker());

        Assert.Equal(satisfied, result.Decision);
        Assert.Equal(
            new TraceEntry("/", "applicant.is-adult@2", expected, "the reason") { NodeId = "n-adult" },
            Assert.Single(result.Trace));
    }

    [Fact]
    public async Task The_invoker_supplies_the_context_of_a_condition()
    {
        var condition = new FixedCondition(RuleOutcome.Satisfied());
        var spy = new SpyRuleInvoker { ConditionContext = "the context" };

        await Evaluate.Full(new ConditionNode(0, "c", 1, condition), spy);

        Assert.Equal(["the context"], condition.Contexts);
    }

    [Fact]
    public async Task Full_mode_traces_every_node_rules_conditions_and_gates()
    {
        var root = Tree.And(
                0,
                Tree.Rule(10, "a") with { Id = "n-a" },
                Condition(20, "c", 1, RuleOutcome.NotSatisfied("c failed")) with { Id = "n-c" })
            with
            {
                Id = "n-root",
            };

        var result = await Evaluate.Full(root, new SpyRuleInvoker());

        Assert.Equal(
            [
                new TraceEntry("/", "and", TraceResult.NotSatisfied) { NodeId = "n-root" },
                new TraceEntry("/10", "a", TraceResult.NotSatisfied) { NodeId = "n-a" },
                new TraceEntry("/20", "c@1", TraceResult.NotSatisfied, "c failed") { NodeId = "n-c" },
            ],
            result.Trace);
    }

    [Fact]
    public async Task A_condition_that_cannot_change_the_result_is_skipped_in_short_circuit_mode()
    {
        var condition = new FixedCondition(RuleOutcome.Satisfied());
        var root = Tree.And(
            0,
            Tree.Rule(10, "a"),
            Tree.Not(20, new ConditionNode(10, "c", 3, condition) { Id = "n-c" }));

        var result = await Evaluate.ShortCircuit(root, new SpyRuleInvoker());

        Assert.False(result.Decision);
        Assert.Empty(condition.Contexts);
        Assert.Equal(
            new TraceEntry("/20/10", "c@3", TraceResult.Skipped) { NodeId = "n-c" },
            result.Trace[^1]);
    }

    [Fact]
    public void A_condition_node_rejects_missing_parts()
    {
        var condition = new FixedCondition(RuleOutcome.Satisfied());

        Assert.ThrowsAny<ArgumentException>(() => new ConditionNode(0, null!, 1, condition));
        Assert.ThrowsAny<ArgumentException>(() => new ConditionNode(0, "c", 1, null!));
    }

    [Fact]
    public async Task Cancellation_is_honoured_before_a_condition() =>
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await new ExpressionEvaluator().EvaluateAsync(
                Condition(0, "c", 1, RuleOutcome.Satisfied()),
                EvaluationMode.Full,
                new SpyRuleInvoker(),
                new CancellationToken(canceled: true)));

    private static ConditionNode Condition(int order, string id, int version, RuleOutcome outcome) =>
        new(order, id, version, new FixedCondition(outcome));

    private sealed class FixedCondition(RuleOutcome outcome) : ICondition
    {
        public List<object> Contexts { get; } = [];

        public RuleOutcome Evaluate(object context)
        {
            Contexts.Add(context);
            return outcome;
        }
    }
}
