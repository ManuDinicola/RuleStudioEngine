using System.Text.Json.Serialization;

namespace RulesEngine.Api.Evaluations;

/// <summary>The outcome of one node.</summary>
internal sealed record TraceEntryResponse
{
    public required string Path { get; init; }

    public required string Node { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? NodeId { get; init; }

    public required string Result { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Reason { get; init; }
}
