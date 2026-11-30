namespace RulesEngine.Domain;

/// <summary>
/// One condition over a context. Implementations are sealed, stateless, thread-safe and marked with
/// <see cref="RuleAttribute"/>.
/// </summary>
/// <typeparam name="TInput">Shape of the context the rule reads.</typeparam>
/// <typeparam name="TParameters">Values from configuration that tune the rule.</typeparam>
public interface IRule<in TInput, in TParameters>
    where TInput : class
    where TParameters : class
{
    /// <summary>Checks the condition.</summary>
    ValueTask<RuleOutcome> EvaluateAsync(TInput input, TParameters parameters, CancellationToken ct);
}
