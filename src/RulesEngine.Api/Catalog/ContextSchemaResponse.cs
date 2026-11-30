using System.Text.Json.Nodes;

namespace RulesEngine.Api.Catalog;

/// <summary>A context schema rule sets can be written against.</summary>
internal sealed record ContextSchemaResponse(string Id, string Name, JsonNode JsonSchema);
