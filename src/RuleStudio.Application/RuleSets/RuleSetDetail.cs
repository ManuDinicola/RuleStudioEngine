namespace RuleStudio.Application.RuleSets;

/// <summary>A rule set with its versions.</summary>
/// <param name="Item">The rule set and its state.</param>
/// <param name="Versions">The versions, newest first.</param>
public sealed record RuleSetDetail(RuleSetListItem Item, IReadOnlyList<RuleSetVersionSummary> Versions);
