using RulesEngine.Domain;

namespace RulesEngine.Application;

/// <summary>Runs registered rules against the inputs bound for one evaluation.</summary>
/// <param name="registry">The registered rules.</param>
/// <param name="inputs">One instance per input type.</param>
public sealed class BoundRuleInvoker(IRuleRegistry registry, IReadOnlyDictionary<Type, object> inputs) : IRuleInvoker
{
    /// <inheritdoc />
    public ValueTask<RuleOutcome> InvokeAsync(RuleNode rule, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(rule);

        return registry.TryGet(rule.RuleId, out var descriptor)
            ? descriptor.InvokeAsync(inputs[descriptor.InputType], rule.Parameters, ct)
            : throw new InvalidOperationException($"Rule '{rule.RuleId}' is not registered.");
    }
}
