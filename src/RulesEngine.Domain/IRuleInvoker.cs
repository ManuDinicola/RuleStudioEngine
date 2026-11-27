namespace RulesEngine.Domain;

/// <summary>Runs the rule behind a rule node. The implementation supplies the rule's input.</summary>
public interface IRuleInvoker
{
    /// <summary>Evaluates the rule referenced by <paramref name="rule"/>.</summary>
    ValueTask<RuleOutcome> InvokeAsync(RuleNode rule, CancellationToken ct);
}
