using System.Text.Json;

namespace RuleStudio.Application.Conditions;

/// <summary>A condition as the library shows it, with the content of its latest version.</summary>
/// <param name="Id">Condition id.</param>
/// <param name="Name">Display name.</param>
/// <param name="Description">Optional description.</param>
/// <param name="ContextSchema">Id of the context schema.</param>
/// <param name="LatestVersion">The highest version.</param>
/// <param name="Match">How the latest version combines its clauses.</param>
/// <param name="Clauses">The clauses of the latest version.</param>
/// <param name="UsedBy">
/// How many rule sets that are not archived use any version, in their draft or a published version.
/// </param>
/// <param name="Archived">Whether the condition is archived.</param>
public sealed record ConditionItem(
    string Id,
    string Name,
    string? Description,
    string ContextSchema,
    int LatestVersion,
    string Match,
    JsonElement Clauses,
    int UsedBy,
    bool Archived);
