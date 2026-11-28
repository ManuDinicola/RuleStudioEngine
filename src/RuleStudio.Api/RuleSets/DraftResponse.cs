using RuleStudio.Domain;

namespace RuleStudio.Api.RuleSets;

/// <summary>The draft of a rule set. Its entity tag is in the <c>ETag</c> header.</summary>
internal sealed record DraftResponse(
    CanvasGraph Graph, int? BasedOnVersion, DateTimeOffset? UpdatedAt, string? UpdatedBy, bool Exists);
