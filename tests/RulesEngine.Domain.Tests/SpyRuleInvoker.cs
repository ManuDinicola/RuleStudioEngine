using RulesEngine.Domain;

namespace RulesEngine.Domain.Tests;

/// <summary>Records every invocation. Rules whose id is listed are satisfied.</summary>
internal sealed class SpyRuleInvoker(params string[] satisfiedIds) : IRuleInvoker
{
    private readonly List<RuleNode> _invoked = [];

    public Func<RuleNode, RuleOutcome>? Behaviour { get; init; }

    /// <summary>What conditions are given as their context.</summary>
    public object ConditionContext { get; init; } = new();

    public IReadOnlyList<RuleNode> Invoked => _invoked;

    public IEnumerable<string> InvokedIds => _invoked.Select(rule => rule.RuleId);

    public ValueTask<RuleOutcome> InvokeAsync(RuleNode rule, CancellationToken ct)
    {
        _invoked.Add(rule);
        return ValueTask.FromResult(Behaviour?.Invoke(rule) ?? new RuleOutcome(satisfiedIds.Contains(rule.RuleId)));
    }

    public RuleOutcome EvaluateCondition(ConditionNode condition) => condition.Condition.Evaluate(ConditionContext);
}
