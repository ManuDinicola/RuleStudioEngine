namespace RuleStudio.Application.Engine;

/// <summary>A rule failed, so there is no decision.</summary>
/// <param name="RuleId">The rule that failed.</param>
/// <param name="NodeId">Id of its node, when it has one.</param>
public sealed record EngineRuleFailure(string RuleId, string? NodeId) : EngineEvaluation;
