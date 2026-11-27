using System.Text.Json.Nodes;

namespace RulesEngine.Api;

/// <summary>A registered rule and the shapes it reads.</summary>
internal sealed record RuleResponse(string Id, string Description, JsonNode InputSchema, JsonNode ParameterSchema);
