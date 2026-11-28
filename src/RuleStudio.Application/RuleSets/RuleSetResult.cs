using RuleStudio.Application.Engine;
using RuleStudio.Application.Graphs;
using RuleStudio.Application.TestCases;

namespace RuleStudio.Application.RuleSets;

/// <summary>The outcome of a rule set operation.</summary>
/// <typeparam name="T">What a successful operation gives.</typeparam>
/// <param name="Value">The result, when <paramref name="Error"/> is <see cref="RuleSetError.None"/>.</param>
/// <param name="Error">Why it was refused.</param>
/// <param name="Detail">What was wrong, for the caller. Never context data.</param>
/// <param name="Problems">The errors of a graph that is malformed or cannot be run.</param>
/// <param name="ContextErrors">What the engine found wrong with a context.</param>
/// <param name="TestRun">The results of the test cases that stopped a publish.</param>
public sealed record RuleSetResult<T>(
    T? Value,
    RuleSetError Error,
    string? Detail = null,
    IReadOnlyList<Problem>? Problems = null,
    IReadOnlyList<EngineContextError>? ContextErrors = null,
    TestCaseRunSummary? TestRun = null);
