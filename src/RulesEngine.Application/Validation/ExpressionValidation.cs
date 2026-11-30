using RulesEngine.Domain;

namespace RulesEngine.Application.Validation;

/// <summary>Result of validating an expression.</summary>
/// <param name="Root">The tree; null when there are errors or a part the reader could not understand.</param>
/// <param name="Errors">Every problem found by validation.</param>
public sealed record ExpressionValidation(Node? Root, IReadOnlyList<ValidationError> Errors)
{
    /// <summary>
    /// The expression has too many nodes. Nothing else was checked, and other errors about it should be dropped.
    /// </summary>
    public bool IsOverNodeLimit { get; init; }
}
