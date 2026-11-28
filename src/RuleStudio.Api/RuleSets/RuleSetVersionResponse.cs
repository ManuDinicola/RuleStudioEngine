namespace RuleStudio.Api.RuleSets;

/// <summary>A version in a rule set's detail. <c>Status</c> is <c>Published</c> or <c>Retired</c>.</summary>
internal sealed record RuleSetVersionResponse(
    int Version, string Status, string PublishedBy, DateTimeOffset PublishedAt, string Comment, bool Broken);
