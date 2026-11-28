using System.Text.Json;

namespace RuleStudio.Application.Conditions;

/// <summary>One version of a condition.</summary>
/// <param name="Version">Version number, from 1.</param>
/// <param name="Match"><c>all</c> or <c>any</c>.</param>
/// <param name="Clauses">The JSON array of clauses.</param>
/// <param name="Comment">Optional comment on the change.</param>
/// <param name="CreatedBy">Who saved it.</param>
/// <param name="CreatedAt">When it was saved.</param>
public sealed record ConditionVersionItem(
    int Version, string Match, JsonElement Clauses, string? Comment, string CreatedBy, DateTimeOffset CreatedAt);
