using RulesEngine.Domain;

namespace RulesEngine.Domain.Tests;

internal static class Tree
{
    public static RuleNode Rule(int order, string id, object? parameters = null) =>
        new(order, id, parameters ?? new object());

    public static GroupNode And(int order, params Node[] children) => new(order, LogicalOperator.And, children);

    public static GroupNode Or(int order, params Node[] children) => new(order, LogicalOperator.Or, children);

    public static GroupNode Xor(int order, params Node[] children) => new(order, LogicalOperator.Xor, children);

    public static GroupNode Not(int order, params Node[] children) => new(order, LogicalOperator.Not, children);
}
