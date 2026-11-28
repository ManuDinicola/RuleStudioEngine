using RuleStudio.Domain;

namespace RuleStudio.Application.Conditions;

/// <summary>The header of a condition with its latest version.</summary>
/// <param name="Header">The header.</param>
/// <param name="Latest">The highest version.</param>
public sealed record StoredCondition(Condition Header, ConditionVersion Latest);
