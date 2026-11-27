using RulesEngine.Domain;

namespace RulesEngine.Domain.Tests;

internal static class Evaluate
{
    public static ValueTask<EvaluationResult> Full(Node root, IRuleInvoker invoker) =>
        new ExpressionEvaluator().EvaluateAsync(
            root, EvaluationMode.Full, invoker, TestContext.Current.CancellationToken);

    public static ValueTask<EvaluationResult> ShortCircuit(Node root, IRuleInvoker invoker) =>
        new ExpressionEvaluator().EvaluateAsync(
            root, EvaluationMode.ShortCircuit, invoker, TestContext.Current.CancellationToken);

    /// <summary>Builds a group over rules "a", "b", ... and satisfies those marked T in <paramref name="values"/>.</summary>
    public static (GroupNode Root, SpyRuleInvoker Spy) Leaves(LogicalOperator op, string values)
    {
        string[] ids = [.. values.Select((_, i) => ((char)('a' + i)).ToString())];
        Node[] leaves = [.. ids.Select((id, i) => Tree.Rule((i + 1) * 10, id))];
        var spy = new SpyRuleInvoker([.. ids.Where((_, i) => values[i] == 'T')]);
        return (new GroupNode(0, op, leaves), spy);
    }
}
