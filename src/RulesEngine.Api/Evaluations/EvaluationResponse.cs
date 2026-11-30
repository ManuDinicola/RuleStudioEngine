using System.Text.Json.Serialization;

namespace RulesEngine.Api.Evaluations;

/// <summary>The response of section 6.2. Rule set fields are absent for an inline expression.</summary>
/// <remarks>Only <c>required</c> members are marked required in the OpenAPI document.</remarks>
internal sealed record EvaluationResponse
{
    public required bool Decision { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? RuleSetId { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? RuleSetVersion { get; init; }

    public required Guid EvaluationId { get; init; }

    public required double DurationMs { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<TraceEntryResponse>? Trace { get; init; }
}
