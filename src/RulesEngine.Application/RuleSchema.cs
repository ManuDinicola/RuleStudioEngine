using System.Text.Json.Nodes;

namespace RulesEngine.Application;

/// <summary>The JSON shapes a rule reads.</summary>
/// <param name="Input">JSON schema of the context.</param>
/// <param name="Parameters">JSON schema of the parameters.</param>
public sealed record RuleSchema(JsonNode Input, JsonNode Parameters);
