namespace RuleStudio.Application.Engine;

/// <summary>The engine made a decision.</summary>
/// <param name="Decision">Result of the expression.</param>
/// <param name="DurationMs">How long the engine took.</param>
/// <param name="Nodes">One result per node of the expression, depth-first, parents before children.</param>
public sealed record EngineDecision(bool Decision, double DurationMs, IReadOnlyList<EngineNodeResult> Nodes)
    : EngineEvaluation;
