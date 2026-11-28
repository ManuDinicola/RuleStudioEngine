using System.Text.Json;
using System.Text.Json.Serialization;
using RuleStudio.Domain;

namespace RuleStudio.Api.Publishing;

internal sealed record VersionDetailResponse(
    int Version,
    string Status,
    string ContextSchema,
    string EvaluationMode,
    CanvasGraph Graph,
    JsonElement Expression,
    string Comment,
    string PublishedBy,
    DateTimeOffset PublishedAt,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? RetiredBy,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateTimeOffset? RetiredAt);
