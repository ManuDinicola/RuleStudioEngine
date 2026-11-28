using System.Text.Json;

namespace RuleStudio.Application.Engine;

/// <summary>A C# rule of the engine.</summary>
/// <param name="Id">Stable id.</param>
/// <param name="DisplayName">Name shown to people.</param>
/// <param name="Description">What the rule checks.</param>
/// <param name="ContextSchema">Id of the context schema the rule reads.</param>
/// <param name="ParameterSchema">JSON schema of the rule's parameters.</param>
/// <param name="Deprecated">Whether the rule should no longer be used.</param>
public sealed record EngineCodeRule(
    string Id,
    string DisplayName,
    string Description,
    string ContextSchema,
    JsonElement ParameterSchema,
    bool Deprecated);
