namespace RulesEngine.Domain;

/// <summary>A leaf node: one rule with its bound parameters.</summary>
/// <param name="Order">Running order among siblings.</param>
/// <param name="RuleId">Stable id of the rule.</param>
/// <param name="Parameters">Bound parameter object of the rule.</param>
public sealed record RuleNode(int Order, string RuleId, object Parameters) : Node(Order);
