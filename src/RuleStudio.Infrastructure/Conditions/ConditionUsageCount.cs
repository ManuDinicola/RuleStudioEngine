namespace RuleStudio.Infrastructure.Conditions;

/// <summary>A row of the condition usage count query.</summary>
internal sealed record ConditionUsageCount(string Condition, int RuleSets);
