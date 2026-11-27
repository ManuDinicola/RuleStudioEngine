using System.Text.Json.Serialization;

namespace RulesEngine.Api;

/// <summary>The outcome of one node.</summary>
internal sealed record TraceEntryResponse(
    string Path,
    string Node,
    string Result,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Reason);
