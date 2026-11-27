using System.Text.Json;

namespace RulesEngine.Api;

/// <summary>The shape of a rule-set definition, for the OpenAPI document.</summary>
internal sealed record RuleSetDefinitionDocument(
    string Id, int Version, string? Description, string? EvaluationMode, JsonElement Expression);
