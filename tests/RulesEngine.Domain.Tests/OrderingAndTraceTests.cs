using RulesEngine.Domain;

namespace RulesEngine.Domain.Tests;

public sealed class OrderingAndTraceTests
{
    [Fact]
    public async Task Siblings_run_in_numeric_order()
    {
        var root = Tree.And(0, Tree.Rule(100, "hundred"), Tree.Rule(9, "nine"), Tree.Rule(-5, "minus-five"));
        var spy = new SpyRuleInvoker("hundred", "nine", "minus-five");

        var result = await Evaluate.Full(root, spy);

        Assert.Equal(["minus-five", "nine", "hundred"], spy.InvokedIds);
        Assert.Equal(["/", "/-5", "/9", "/100"], result.Trace.Select(e => e.Path));
    }

    [Fact]
    public async Task Trace_matches_the_spec_example()
    {
        var root = Tree.And(
            0,
            Tree.Rule(10, "applicant.minimum-age"),
            Tree.Or(20, Tree.Rule(10, "applicant.country-in"), Tree.Rule(20, "loan.has-guarantor")),
            Tree.Not(30, Tree.Rule(10, "applicant.is-blacklisted")));
        var spy = new SpyRuleInvoker
        {
            Behaviour = rule => rule.RuleId switch
            {
                "applicant.country-in" => RuleOutcome.NotSatisfied("FR is not in [BE, LU, NL]"),
                "applicant.is-blacklisted" => RuleOutcome.NotSatisfied(),
                _ => RuleOutcome.Satisfied(),
            },
        };

        var result = await Evaluate.Full(root, spy);

        Assert.True(result.Decision);
        Assert.Equal(
            [
                new TraceEntry("/", "and", TraceResult.Satisfied),
                new TraceEntry("/10", "applicant.minimum-age", TraceResult.Satisfied),
                new TraceEntry("/20", "or", TraceResult.Satisfied),
                new TraceEntry("/20/10", "applicant.country-in", TraceResult.NotSatisfied, "FR is not in [BE, LU, NL]"),
                new TraceEntry("/20/20", "loan.has-guarantor", TraceResult.Satisfied),
                new TraceEntry("/30", "not", TraceResult.Satisfied),
                new TraceEntry("/30/10", "applicant.is-blacklisted", TraceResult.NotSatisfied),
            ],
            result.Trace);
    }

    [Fact]
    public async Task Unsatisfied_groups_are_traced_with_their_operator_name()
    {
        var root = Tree.Xor(0, Tree.Rule(10, "a"), Tree.Rule(20, "b"));

        var result = await Evaluate.Full(root, new SpyRuleInvoker("a", "b"));

        Assert.Equal(new TraceEntry("/", "xor", TraceResult.NotSatisfied), result.Trace[0]);
    }

    [Theory]
    [InlineData(true, TraceResult.Satisfied)]
    [InlineData(false, TraceResult.NotSatisfied)]
    public async Task Single_rule_root_has_one_entry_at_slash(bool satisfied, TraceResult expected)
    {
        var spy = new SpyRuleInvoker { Behaviour = _ => new RuleOutcome(satisfied, "why") };

        var result = await Evaluate.Full(Tree.Rule(0, "a"), spy);

        Assert.Equal(satisfied, result.Decision);
        Assert.Equal(new TraceEntry("/", "a", expected, "why"), Assert.Single(result.Trace));
    }

    [Fact]
    public async Task Repeated_rule_id_is_invoked_with_each_nodes_parameters()
    {
        var root = Tree.And(0, Tree.Rule(20, "a", "second"), Tree.Rule(10, "a", "first"));
        var spy = new SpyRuleInvoker("a");

        await Evaluate.Full(root, spy);

        Assert.Equal(["first", "second"], spy.Invoked.Select(r => (string)r.Parameters));
    }
}
