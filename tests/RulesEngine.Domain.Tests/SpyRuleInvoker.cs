using RulesEngine.Domain;

namespace RulesEngine.Domain.Tests;

/// <summary>Records every invocation. Rules whose id is listed are satisfied.</summary>
internal sealed class SpyRuleInvoker(params string[] satisfiedIds) : IRuleInvoker
{
    private readonly List<RuleNode> _invoked = [];

    public Func<RuleNode, RuleOutcome>? Behaviour { get; init; }

    public IReadOnlyList<RuleNode> Invoked => _invoked;

    public IEnumerable<string> InvokedIds => _invoked.Select(rule => rule.RuleId);

    public ValueTask<RuleOutcome> InvokeAsync(RuleNode rule, CancellationToken ct)
    {
        _invoked.Add(rule);
        return ValueTask.FromResult(Behaviour?.Invoke(rule) ?? new RuleOutcome(satisfiedIds.Contains(rule.RuleId)));
    }
}
