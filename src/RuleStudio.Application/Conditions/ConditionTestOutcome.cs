namespace RuleStudio.Application.Conditions;

/// <summary>What a quick test led to.</summary>
/// <param name="Result">Whether the condition is true for the context.</param>
/// <param name="Reason">The engine's reason. It quotes the context, so it is never logged.</param>
public sealed record ConditionTestOutcome(bool Result, string? Reason);
