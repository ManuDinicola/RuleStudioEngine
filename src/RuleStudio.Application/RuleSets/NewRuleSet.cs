namespace RuleStudio.Application.RuleSets;

/// <summary>A rule set to create, as the caller sent it: any member may be missing.</summary>
/// <param name="Id">Rule set id, a slug.</param>
/// <param name="Name">Display name.</param>
/// <param name="Description">Optional description.</param>
/// <param name="ContextSchema">Id of a context schema of the engine.</param>
public sealed record NewRuleSet(string? Id, string? Name, string? Description, string? ContextSchema);
