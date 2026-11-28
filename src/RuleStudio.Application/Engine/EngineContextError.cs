namespace RuleStudio.Application.Engine;

/// <summary>A problem with one field of a context. It never contains a context value.</summary>
/// <param name="Field">CamelCase path such as <c>applicant.age</c>; empty for the context itself.</param>
/// <param name="Message">What is wrong with the field.</param>
public sealed record EngineContextError(string Field, string Message);
