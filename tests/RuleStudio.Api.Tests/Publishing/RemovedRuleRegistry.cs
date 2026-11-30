using System.Diagnostics.CodeAnalysis;
using RulesEngine.Application.Ports.Driven;
using RulesEngine.Application.Rules;

namespace RuleStudio.Api.Tests.Publishing;

/// <summary>A registry without one of the code rules, as an engine whose rule was removed.</summary>
internal sealed class RemovedRuleRegistry(IRuleRegistry inner, string ruleId) : IRuleRegistry
{
    public IReadOnlyList<RuleDescriptor> Rules => [.. inner.Rules.Where(rule => rule.Id != ruleId)];

    public bool TryGet(string id, [NotNullWhen(true)] out RuleDescriptor? rule)
    {
        rule = null;
        return !string.Equals(id, ruleId, StringComparison.OrdinalIgnoreCase) && inner.TryGet(id, out rule);
    }
}
