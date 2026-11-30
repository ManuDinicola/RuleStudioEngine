using System.Text.Json.Nodes;

namespace RulesEngine.Api.Catalog;

/// <summary>A registered rule, the context schema it reads and the shape of its parameters.</summary>
internal sealed record RuleResponse(
    string Id,
    string DisplayName,
    string Description,
    string ContextSchema,
    JsonNode ParameterSchema,
    bool Deprecated);
