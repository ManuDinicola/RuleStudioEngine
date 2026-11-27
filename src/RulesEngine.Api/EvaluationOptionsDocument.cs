namespace RulesEngine.Api;

/// <summary>The shape of the request options, for the OpenAPI document.</summary>
internal sealed record EvaluationOptionsDocument(string? EvaluationMode, bool? IncludeTrace);
