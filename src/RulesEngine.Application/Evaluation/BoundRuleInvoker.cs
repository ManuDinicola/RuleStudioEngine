using System.Text.Json;
using RulesEngine.Application.Ports.Driven;
using RulesEngine.Domain;

namespace RulesEngine.Application.Evaluation;

/// <summary>Runs registered rules against the inputs bound for one evaluation, and conditions on its context.</summary>
/// <param name="registry">The registered rules.</param>
/// <param name="inputs">One instance per input type.</param>
/// <param name="context">The context JSON that conditions read.</param>
public sealed class BoundRuleInvoker(
    IRuleRegistry registry, IReadOnlyDictionary<Type, object> inputs, JsonElement context) : IRuleInvoker
{
    /// <inheritdoc />
    public ValueTask<RuleOutcome> InvokeAsync(RuleNode rule, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(rule);

        return registry.TryGet(rule.RuleId, out var descriptor)
            ? descriptor.InvokeAsync(inputs[descriptor.InputType], rule.Parameters, ct)
            : throw new InvalidOperationException($"Rule '{rule.RuleId}' is not registered.");
    }

    /// <inheritdoc />
    public RuleOutcome EvaluateCondition(ConditionNode condition)
    {
        ArgumentNullException.ThrowIfNull(condition);

        return condition.Condition.Evaluate(context);
    }
}
