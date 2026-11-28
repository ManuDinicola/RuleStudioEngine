using System.Text.Json;

namespace RuleStudio.Application.TestCases;

/// <summary>A test case to create, or the new content of one.</summary>
/// <param name="Name">Unique within the rule set.</param>
/// <param name="Context">A JSON object. It may hold personal data: never log or audit it.</param>
/// <param name="ExpectedDecision">The decision the rule set must give.</param>
public sealed record TestCaseInput(string? Name, JsonElement Context, bool? ExpectedDecision);
