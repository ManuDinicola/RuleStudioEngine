namespace RuleStudio.Api.RuleSets;

/// <summary>A rule set as the list shows it, with its versions, newest first.</summary>
internal sealed record RuleSetDetailResponse(
    string Id,
    string Name,
    string? Description,
    string ContextSchema,
    int? ActiveVersion,
    bool HasDraft,
    string? DraftUpdatedBy,
    DateTimeOffset? DraftUpdatedAt,
    string? LastPublishedBy,
    DateTimeOffset? LastPublishedAt,
    bool Archived,
    IReadOnlyList<RuleSetVersionResponse> Versions);
