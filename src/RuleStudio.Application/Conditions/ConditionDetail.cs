namespace RuleStudio.Application.Conditions;

/// <summary>A condition with all its versions.</summary>
/// <param name="Item">The condition as the library shows it.</param>
/// <param name="Versions">The versions, newest first.</param>
public sealed record ConditionDetail(ConditionItem Item, IReadOnlyList<ConditionVersionItem> Versions);
