namespace RulesEngine.Application.Contexts;

/// <summary>A problem with one field of the context. Never contains a context value.</summary>
/// <param name="Field">CamelCase path such as <c>applicant.age</c>; empty for the context itself.</param>
/// <param name="Message">What is wrong with the field.</param>
/// <param name="RuleIds">Rules that need the field.</param>
public sealed record ContextError(string Field, string Message, IReadOnlyList<string> RuleIds);
