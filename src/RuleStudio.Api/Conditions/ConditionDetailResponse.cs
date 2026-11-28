using System.Text.Json;
using RuleStudio.Application.Conditions;

namespace RuleStudio.Api.Conditions;

/// <summary>A condition as the list shows it, with all its versions, newest first.</summary>
internal sealed record ConditionDetailResponse(
    string Id,
    string Name,
    string? Description,
    string ContextSchema,
    int LatestVersion,
    string Match,
    JsonElement Clauses,
    int UsedBy,
    bool Archived,
    IReadOnlyList<ConditionVersionItem> Versions);
