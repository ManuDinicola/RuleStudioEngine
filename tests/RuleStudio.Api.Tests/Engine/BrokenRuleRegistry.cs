using System.Diagnostics.CodeAnalysis;
using RulesEngine.Application.Ports.Driven;
using RulesEngine.Application.Rules;

namespace RuleStudio.Api.Tests.Engine;

internal sealed class BrokenRuleRegistry(IRuleRegistry inner, string ruleId) : IRuleRegistry
{
    public IReadOnlyList<RuleDescriptor> Rules => inner.Rules;

    public bool TryGet(string id, [NotNullWhen(true)] out RuleDescriptor? rule)
    {
        var found = inner.TryGet(id, out rule);
        if (found && id == ruleId)
        {
            rule = rule! with { InvokeAsync = (_, _, _) => throw new InvalidOperationException("broken") };
        }

        return found;
    }
}
