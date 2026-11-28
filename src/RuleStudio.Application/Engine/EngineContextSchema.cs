using System.Text.Json;

namespace RuleStudio.Application.Engine;

/// <summary>A context schema rule sets can be written against.</summary>
/// <param name="Id">Stable id.</param>
/// <param name="Name">Name shown to people.</param>
/// <param name="JsonSchema">JSON schema of a context.</param>
public sealed record EngineContextSchema(string Id, string Name, JsonElement JsonSchema);
