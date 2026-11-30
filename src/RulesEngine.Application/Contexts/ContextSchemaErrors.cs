using RulesEngine.Application.Validation;

namespace RulesEngine.Application.Contexts;

/// <summary>Problems with the context schema that a definition or a request names.</summary>
public static class ContextSchemaErrors
{
    /// <summary>Where the schema is named, in a rule-set definition and in an evaluation request.</summary>
    public const string Location = "contextSchema";

    /// <summary>No context schema has this id.</summary>
    public static ValidationError Unknown(string id) => new(Location, $"unknown context schema '{id}'");
}
