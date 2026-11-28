using System.Text.Json;

namespace RuleStudio.Application.TestCases;

/// <summary>A stored test case.</summary>
/// <param name="Id">A version 7 UUID.</param>
/// <param name="Name">Name, unique within the rule set.</param>
/// <param name="Context">The context. It may hold personal data: never log or audit it.</param>
/// <param name="ExpectedDecision">The decision the rule set must give.</param>
/// <param name="UpdatedAt">When it was last saved.</param>
/// <param name="UpdatedBy">Who last saved it.</param>
public sealed record TestCaseItem(
    Guid Id,
    string Name,
    JsonElement Context,
    bool ExpectedDecision,
    DateTimeOffset UpdatedAt,
    string UpdatedBy);
