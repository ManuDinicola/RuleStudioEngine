using System.Text.Json.Nodes;

namespace RuleStudio.Application.Graphs;

/// <summary>The result of <see cref="ExpressionBuilder.Build"/>.</summary>
/// <param name="Expression">The engine expression, or <see langword="null"/> when there are problems.</param>
/// <param name="Problems">Why the graph could not be converted. Empty on success.</param>
public sealed record ExpressionBuildResult(JsonNode? Expression, IReadOnlyList<Problem> Problems);
