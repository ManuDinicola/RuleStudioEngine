namespace RulesEngine.Domain;

/// <summary>What a rule returns.</summary>
/// <param name="IsSatisfied">Whether the rule's condition holds.</param>
/// <param name="Reason">Optional explanation. May contain personal data: never log it at Information or above.</param>
public readonly record struct RuleOutcome(bool IsSatisfied, string? Reason = null)
{
    /// <summary>The condition holds.</summary>
    public static RuleOutcome Satisfied(string? reason = null) => new(true, reason);

    /// <summary>The condition does not hold.</summary>
    public static RuleOutcome NotSatisfied(string? reason = null) => new(false, reason);
}
