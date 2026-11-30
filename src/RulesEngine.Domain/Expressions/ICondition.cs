namespace RulesEngine.Domain;

/// <summary>A compiled no-code condition. Implementations are stateless, thread-safe and never throw.</summary>
public interface ICondition
{
    /// <summary>Evaluates the condition.</summary>
    /// <param name="context">
    /// The context in the form the condition was compiled for; the engine passes the context JSON.
    /// </param>
    /// <returns>
    /// Whether the condition holds, with a generated reason. The reason contains context values: never log it.
    /// </returns>
    RuleOutcome Evaluate(object context);
}
