namespace RulesEngine.Api;

/// <summary>A loaded rule set and its versions.</summary>
internal sealed record RuleSetSummaryResponse(string Id, int LatestVersion, IReadOnlyList<int> Versions);
