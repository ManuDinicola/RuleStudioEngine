using System.Text.Json;

namespace RuleStudio.Application.Conditions;

/// <summary>The next version of a condition. Name and description replace those of the condition.</summary>
/// <param name="Name">Display name.</param>
/// <param name="Description">Optional description.</param>
/// <param name="Match"><c>all</c> or <c>any</c>.</param>
/// <param name="Clauses">The JSON array of clauses.</param>
/// <param name="Comment">Optional comment on the change.</param>
public sealed record NewConditionVersion(
    string? Name, string? Description, string? Match, JsonElement Clauses, string? Comment);
