using RuleStudio.Domain;

namespace RuleStudio.Application.Graphs;

/// <summary>The result of <see cref="ExpressionImporter.Import"/>.</summary>
/// <param name="Graph">The canvas graph, or <see langword="null"/> when there are problems.</param>
/// <param name="Conditions">
/// The inline condition definitions found, one per pinned version. Empty when there are problems.
/// </param>
/// <param name="Problems">Why the definition could not be imported. Empty on success.</param>
public sealed record ImportResult(
    CanvasGraph? Graph,
    IReadOnlyDictionary<ConditionRef, ConditionDefinition> Conditions,
    IReadOnlyList<Problem> Problems);
