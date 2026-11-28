using RuleStudio.Application.Graphs;

namespace RuleStudio.Application.Engine;

/// <summary>The engine rejects the expression, so nothing was evaluated.</summary>
/// <param name="Problems">The engine's errors.</param>
public sealed record EngineExpressionInvalid(IReadOnlyList<Problem> Problems) : EngineEvaluation;
