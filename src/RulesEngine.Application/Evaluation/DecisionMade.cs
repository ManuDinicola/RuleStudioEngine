using RulesEngine.Domain;

namespace RulesEngine.Application.Evaluation;

/// <summary>The expression was evaluated.</summary>
/// <param name="Decision">Result of the expression.</param>
/// <param name="RuleSetId">Rule set used; null for an inline expression.</param>
/// <param name="RuleSetVersion">Version used; null for an inline expression.</param>
/// <param name="Trace">What each node returned.</param>
public sealed record DecisionMade(
    bool Decision, string? RuleSetId, int? RuleSetVersion, IReadOnlyList<TraceEntry> Trace) : EvaluationOutcome;
