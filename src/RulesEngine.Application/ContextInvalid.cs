namespace RulesEngine.Application;

/// <summary>The context does not fit what the rules read. No rule ran.</summary>
/// <param name="Errors">Every problem found.</param>
public sealed record ContextInvalid(IReadOnlyList<ContextError> Errors) : EvaluationOutcome;
