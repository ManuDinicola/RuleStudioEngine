namespace RulesEngine.Application.Validation;

/// <summary>Size limits of an expression.</summary>
/// <param name="MaxDepth">Deepest allowed node; the root is depth 1.</param>
/// <param name="MaxNodes">Largest allowed number of nodes, groups and rules alike.</param>
public sealed record ExpressionLimits(int MaxDepth, int MaxNodes);
