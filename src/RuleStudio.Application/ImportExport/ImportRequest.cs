using System.Text.Json;

namespace RuleStudio.Application.ImportExport;

/// <summary>A rule set to import, as the caller sent it: any member may be missing.</summary>
/// <param name="Id">Id of the new rule set, a slug.</param>
/// <param name="Name">Display name.</param>
/// <param name="Description">Optional description.</param>
/// <param name="Definition">
/// A SPEC 1 rule-set definition (<see cref="Graphs.ExpressionImporter"/>). Its own <c>id</c>, <c>version</c> and
/// <c>description</c> are not used.
/// </param>
public sealed record ImportRequest(string? Id, string? Name, string? Description, JsonElement Definition);
