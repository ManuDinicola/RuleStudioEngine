using RuleStudio.Application.Engine;
using RuleStudio.Application.Graphs;

namespace RuleStudio.Application.Conditions;

/// <summary>The outcome of a condition operation.</summary>
/// <typeparam name="T">What a successful operation gives.</typeparam>
/// <param name="Value">The result, when <paramref name="Error"/> is <see cref="ConditionError.None"/>.</param>
/// <param name="Error">Why it was refused.</param>
/// <param name="Detail">What was wrong, for the caller. Never context data.</param>
/// <param name="Problems">The engine's errors in a rejected definition.</param>
/// <param name="ContextErrors">What is wrong with the context of a quick test.</param>
public sealed record ConditionResult<T>(
    T? Value,
    ConditionError Error,
    string? Detail = null,
    IReadOnlyList<Problem>? Problems = null,
    IReadOnlyList<EngineContextError>? ContextErrors = null);
