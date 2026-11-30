using System.ComponentModel.DataAnnotations;
using RulesEngine.Application.Validation;

namespace RulesEngine.Application.Evaluation;

/// <summary>What callers may send, whichever adapter they come through. Read once at startup.</summary>
public sealed record EvaluationLimitOptions
{
    /// <summary>Whether callers may send their own expression.</summary>
    public bool AllowInlineExpressions { get; set; } = true;

    /// <summary>Deepest allowed expression; the root is depth 1. Capped so that recursion stays safe.</summary>
    [Range(1, 100)]
    public int MaxDepth { get; set; } = 10;

    /// <summary>Largest allowed number of nodes in one expression.</summary>
    [Range(1, int.MaxValue)]
    public int MaxNodes { get; set; } = 200;

    /// <summary>Largest accepted request body.</summary>
    [Range(1, int.MaxValue)]
    public int MaxRequestBodyBytes { get; set; } = 262144;

    /// <summary>The limits on one expression.</summary>
    public ExpressionLimits Expression => new(MaxDepth, MaxNodes);
}
