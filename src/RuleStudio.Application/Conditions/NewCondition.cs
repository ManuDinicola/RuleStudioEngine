using System.Text.Json;

namespace RuleStudio.Application.Conditions;

/// <summary>A condition to create (SPEC 2 section 5.1). Every member comes from outside and is checked.</summary>
/// <param name="Id">A slug no condition and no code rule has.</param>
/// <param name="Name">Display name.</param>
/// <param name="Description">Optional description.</param>
/// <param name="ContextSchema">Id of a context schema of the engine.</param>
/// <param name="Match"><c>all</c> or <c>any</c>.</param>
/// <param name="Clauses">The JSON array of clauses.</param>
public sealed record NewCondition(
    string? Id, string? Name, string? Description, string? ContextSchema, string? Match, JsonElement Clauses);
