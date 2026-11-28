namespace RuleStudio.Application.Engine;

/// <summary>The context does not fit the context schema, or cannot be read.</summary>
/// <param name="Errors">What is wrong.</param>
public sealed record EngineContextInvalid(IReadOnlyList<EngineContextError> Errors) : EngineEvaluation;
