using RulesEngine.Domain;

namespace RulesEngine.Domain.Tests;

public sealed class FailureTests
{
    [Fact]
    public async Task Throwing_rule_reports_rule_id_and_path()
    {
        var failure = new InvalidOperationException("applicant is 17 years old");
        var root = Tree.And(
            0,
            Tree.Rule(10, "a"),
            Tree.Or(20, Tree.Rule(10, "broken"), Tree.Rule(20, "b")));
        var spy = new SpyRuleInvoker
        {
            Behaviour = rule => rule.RuleId == "broken" ? throw failure : RuleOutcome.Satisfied(),
        };

        var thrown = await Assert.ThrowsAsync<RuleFailedException>(async () => await Evaluate.Full(root, spy));

        Assert.Equal("broken", thrown.RuleId);
        Assert.Equal("/20/10", thrown.Path);
        Assert.Same(failure, thrown.InnerException);
        Assert.DoesNotContain(failure.Message, thrown.Message, StringComparison.Ordinal);
        Assert.Equal(["a", "broken"], spy.InvokedIds);
    }

    [Fact]
    public async Task Cancellation_propagates_and_stops_evaluation()
    {
        using var source = new CancellationTokenSource();
        var spy = new SpyRuleInvoker
        {
            Behaviour = _ =>
            {
                source.Cancel();
                return RuleOutcome.Satisfied();
            },
        };
        var root = Tree.And(0, Tree.Rule(10, "a"), Tree.Rule(20, "b"));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await new ExpressionEvaluator().EvaluateAsync(root, EvaluationMode.Full, spy, source.Token));

        Assert.Equal(["a"], spy.InvokedIds);
    }

    [Fact]
    public async Task Rule_observing_cancellation_is_not_a_rule_failure()
    {
        using var source = new CancellationTokenSource();
        var spy = new SpyRuleInvoker
        {
            Behaviour = _ =>
            {
                source.Cancel();
                throw new OperationCanceledException(source.Token);
            },
        };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await new ExpressionEvaluator().EvaluateAsync(
                Tree.Rule(0, "a"), EvaluationMode.Full, spy, source.Token));
    }

    [Fact]
    public async Task Already_cancelled_token_invokes_nothing()
    {
        var spy = new SpyRuleInvoker("a", "b");
        var root = Tree.And(0, Tree.Rule(10, "a"), Tree.Rule(20, "b"));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await new ExpressionEvaluator().EvaluateAsync(
                root, EvaluationMode.Full, spy, new CancellationToken(canceled: true)));

        Assert.Empty(spy.Invoked);
    }

    [Fact]
    public async Task Rule_cancelling_on_its_own_is_a_rule_failure()
    {
        var spy = new SpyRuleInvoker { Behaviour = _ => throw new OperationCanceledException() };

        var thrown = await Assert.ThrowsAsync<RuleFailedException>(
            async () => await Evaluate.Full(Tree.Rule(0, "a"), spy));

        Assert.Equal("a", thrown.RuleId);
        Assert.Equal("/", thrown.Path);
    }
}
