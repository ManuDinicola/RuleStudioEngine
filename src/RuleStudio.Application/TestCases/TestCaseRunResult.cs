using System.Text.Json.Serialization;

namespace RuleStudio.Application.TestCases;

/// <summary>The result of one test case.</summary>
/// <param name="CaseId">The test case.</param>
/// <param name="Name">Its name.</param>
/// <param name="Expected">The decision it expects.</param>
/// <param name="Actual">The decision the engine gave; absent when it gave none.</param>
/// <param name="Passed">Whether the engine gave the expected decision.</param>
/// <param name="Error">Why there is no decision. It can name context fields: never log or audit it.</param>
public sealed record TestCaseRunResult(
    Guid CaseId,
    string Name,
    bool Expected,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? Actual,
    bool Passed,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Error);
