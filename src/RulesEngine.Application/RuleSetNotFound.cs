namespace RulesEngine.Application;

/// <summary>No loaded rule set has the requested id and version.</summary>
public sealed record RuleSetNotFound : EvaluationOutcome;
