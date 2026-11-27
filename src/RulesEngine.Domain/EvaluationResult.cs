namespace RulesEngine.Domain;

/// <summary>Decision of an evaluation, with its trace.</summary>
/// <param name="Decision">Result of the root node.</param>
/// <param name="Trace">One entry per node, depth-first, parents before children.</param>
public sealed record EvaluationResult(bool Decision, IReadOnlyList<TraceEntry> Trace);
