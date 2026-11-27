namespace RulesEngine.Application;

/// <summary>The inline expression is invalid. No rule ran.</summary>
/// <param name="Errors">Every problem found.</param>
public sealed record ExpressionInvalid(IReadOnlyList<ValidationError> Errors) : EvaluationOutcome;
