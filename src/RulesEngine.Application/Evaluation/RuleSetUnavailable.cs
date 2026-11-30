namespace RulesEngine.Application.Evaluation;

/// <summary>
/// The requested rule set version exists but cannot be served: it failed validation, or nothing is loaded yet.
/// </summary>
public sealed record RuleSetUnavailable : EvaluationOutcome;
