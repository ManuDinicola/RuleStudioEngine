namespace RulesEngine.Api.Evaluations;

/// <summary>The shape of the request options, for the OpenAPI document.</summary>
internal sealed record EvaluationOptionsDocument
{
    public string? EvaluationMode { get; init; }

    public bool? IncludeTrace { get; init; }
}
