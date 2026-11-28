namespace RuleStudio.Application.Conditions;

/// <summary>A draft or rule set version that pins a version of a condition.</summary>
/// <param name="RuleSetId">Rule set id.</param>
/// <param name="RuleSetName">Rule set name.</param>
/// <param name="Version">The rule set version, or <see langword="null"/> for the draft.</param>
/// <param name="ConditionVersion">The pinned condition version.</param>
/// <param name="Status"><c>Draft</c>, <c>Published</c> or <c>Retired</c>.</param>
public sealed record ConditionUsage(
    string RuleSetId, string RuleSetName, int? Version, int ConditionVersion, string Status);
