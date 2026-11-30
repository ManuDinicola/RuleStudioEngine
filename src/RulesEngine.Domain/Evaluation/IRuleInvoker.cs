namespace RulesEngine.Domain;

/// <summary>Runs the rules and conditions of an expression. The implementation supplies their input.</summary>
public interface IRuleInvoker
{
    /// <summary>Evaluates the rule referenced by <paramref name="rule"/>.</summary>
    ValueTask<RuleOutcome> InvokeAsync(RuleNode rule, CancellationToken ct);

    /// <summary>Evaluates <paramref name="condition"/> on the context.</summary>
    RuleOutcome EvaluateCondition(ConditionNode condition);
}
