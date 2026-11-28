using System.Text.Json;

namespace RuleStudio.Api.Catalog;

/// <summary>A C# rule of the engine and how often Studio's rules use it.</summary>
internal sealed record CodeRuleResponse(
    string Id,
    string DisplayName,
    string Description,
    string ContextSchema,
    JsonElement ParameterSchema,
    bool Deprecated,
    int UsedBy);
