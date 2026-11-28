using System.Text.Json.Serialization;

namespace RuleStudio.Api.Publishing;

internal sealed record RetireResponse(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? ActiveVersion);
