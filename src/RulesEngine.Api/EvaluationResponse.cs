using System.Text.Json.Serialization;

namespace RulesEngine.Api;

/// <summary>The response of section 6.2. Rule set fields are absent for an inline expression.</summary>
internal sealed record EvaluationResponse(
    bool Decision,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? RuleSetId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? RuleSetVersion,
    Guid EvaluationId,
    double DurationMs,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<TraceEntryResponse>? Trace);
