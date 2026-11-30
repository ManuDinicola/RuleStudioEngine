namespace RulesEngine.Application.Contexts;

/// <summary>An input type an expression needs, with the rules that read it.</summary>
/// <param name="InputType">Type the context must bind to.</param>
/// <param name="RuleIds">Rules that use this type.</param>
public sealed record InputRequirement(Type InputType, IReadOnlyList<string> RuleIds);
