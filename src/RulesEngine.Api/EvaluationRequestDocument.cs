using System.Text.Json;

namespace RulesEngine.Api;

/// <summary>The shape of an evaluation request, for the OpenAPI document. Requests are parsed by hand.</summary>
internal sealed record EvaluationRequestDocument(
    string? RuleSetId,
    int? RuleSetVersion,
    JsonElement? Expression,
    JsonElement Context,
    EvaluationOptionsDocument? Options);
