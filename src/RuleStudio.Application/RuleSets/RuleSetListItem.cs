namespace RuleStudio.Application.RuleSets;

/// <summary>A rule set and its state, as the list shows it.</summary>
/// <param name="Id">Rule set id.</param>
/// <param name="Name">Display name.</param>
/// <param name="Description">Optional description.</param>
/// <param name="ContextSchema">Id of the context schema.</param>
/// <param name="ActiveVersion">The highest published version, if any.</param>
/// <param name="HasDraft">Whether a draft is stored.</param>
/// <param name="DraftUpdatedBy">Who last saved the draft.</param>
/// <param name="DraftUpdatedAt">When the draft was last saved.</param>
/// <param name="LastPublishedBy">Who published last, whether or not that version is retired.</param>
/// <param name="LastPublishedAt">When that was.</param>
/// <param name="Archived">Whether the rule set is archived.</param>
public sealed record RuleSetListItem(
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
    bool Archived);
