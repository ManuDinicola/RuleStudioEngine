using RuleStudio.Domain;

namespace RuleStudio.Application.RuleSets;

/// <summary>A published version without its content.</summary>
/// <param name="Version">Version number.</param>
/// <param name="Status">Whether it is published or retired.</param>
/// <param name="PublishedBy">Who published it.</param>
/// <param name="PublishedAt">When it was published.</param>
/// <param name="Comment">Why it was published.</param>
public sealed record RuleSetVersionSummary(
    int Version, RuleSetVersionStatus Status, string PublishedBy, DateTimeOffset PublishedAt, string Comment);
