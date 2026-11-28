using System.Text.Json.Serialization;

namespace RuleStudio.Application.TestRuns;

/// <summary>What one canvas node did in a test run.</summary>
/// <param name="NodeId">The canvas node.</param>
/// <param name="Result"><c>Satisfied</c>, <c>NotSatisfied</c>, <c>Skipped</c> or <c>Error</c>.</param>
/// <param name="Reason">The rule's reason. It can quote the context: never log or audit it.</param>
public sealed record TestRunNode(
    string? NodeId,
    string Result,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Reason = null);
