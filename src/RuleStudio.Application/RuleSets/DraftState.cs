using RuleStudio.Domain;

namespace RuleStudio.Application.RuleSets;

/// <summary>What the editor works on: the stored draft, or what a new draft would start from.</summary>
/// <param name="Graph">The canvas graph.</param>
/// <param name="BasedOnVersion">The version the draft started from, if any.</param>
/// <param name="UpdatedAt">When the stored draft was last saved.</param>
/// <param name="UpdatedBy">Who saved it.</param>
/// <param name="Exists">Whether a draft is stored.</param>
/// <param name="ETag">The entity tag a save must send in <c>If-Match</c>, with its quotes.</param>
public sealed record DraftState(
    CanvasGraph Graph,
    int? BasedOnVersion,
    DateTimeOffset? UpdatedAt,
    string? UpdatedBy,
    bool Exists,
    string ETag);
