namespace RuleStudio.Application.Publishing;

/// <summary>What to publish.</summary>
/// <param name="DraftEtag">The entity tag of the draft the publisher saw, with its quotes.</param>
/// <param name="Comment">Why it is published: at least 5 characters.</param>
public sealed record PublishRequest(string? DraftEtag, string? Comment);
