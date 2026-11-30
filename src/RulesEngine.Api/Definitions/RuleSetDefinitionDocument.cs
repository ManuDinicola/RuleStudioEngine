using System.ComponentModel;
using System.Text.Json;
using RulesEngine.Api.Evaluations;

namespace RulesEngine.Api.Definitions;

/// <summary>The shape of a rule-set definition, for the OpenAPI document.</summary>
internal sealed record RuleSetDefinitionDocument
{
    public required string Id { get; init; }

    public required int Version { get; init; }

    public string? Description { get; init; }

    public string? EvaluationMode { get; init; }

    public required string ContextSchema { get; init; }

    [Description(ExpressionDescription.Text)]
    public required JsonElement Expression { get; init; }
}
