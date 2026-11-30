using System.Text.Json;

namespace RulesEngine.Api.Evaluations;

/// <summary>The shape of an evaluation request, for the OpenAPI document. Requests are parsed by hand.</summary>
internal sealed record EvaluationRequestDocument
{
    /// <summary>Exactly one of this and <c>expression</c> must be sent.</summary>
    public string? RuleSetId { get; init; }

    public int? RuleSetVersion { get; init; }

    public JsonElement? Expression { get; init; }

    /// <summary>Required with <c>expression</c>, and only allowed with it.</summary>
    public string? ContextSchema { get; init; }

    public required JsonElement Context { get; init; }

    public EvaluationOptionsDocument? Options { get; init; }
}
