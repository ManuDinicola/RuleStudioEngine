using System.Text.Json;

namespace RuleStudio.Domain;

/// <summary>A context and the decision a rule set must give for it.</summary>
public sealed class TestCase
{
    /// <summary>Test case id, a version 7 UUID.</summary>
    public required Guid Id { get; init; }

    /// <summary>Id of the rule set.</summary>
    public required string RuleSetId { get; init; }

    /// <summary>Name, unique within the rule set.</summary>
    public required string Name { get; set; }

    /// <summary>The context to evaluate. It may hold personal data: never log or audit it.</summary>
    public required JsonElement Context { get; set; }

    /// <summary>The decision the rule set must give.</summary>
    public required bool ExpectedDecision { get; set; }

    /// <summary>When the test case was last saved.</summary>
    public required DateTimeOffset UpdatedAt { get; set; }

    /// <summary>Who last saved it.</summary>
    public required string UpdatedBy { get; set; }
}
