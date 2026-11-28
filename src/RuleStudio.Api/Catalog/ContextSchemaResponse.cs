using System.Text.Json;

namespace RuleStudio.Api.Catalog;

/// <summary>A context schema rule sets can be written against.</summary>
internal sealed record ContextSchemaResponse(string Id, string Name, JsonElement JsonSchema);
