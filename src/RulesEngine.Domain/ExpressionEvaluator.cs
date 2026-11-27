using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace RulesEngine.Domain;

/// <summary>Evaluates an expression tree. Stateless and thread-safe.</summary>
public sealed class ExpressionEvaluator
{
    private const string RootPath = "/";

    /// <summary>Evaluates <paramref name="root"/> depth-first, siblings in ascending order.</summary>
    [SuppressMessage("Performance", "CA1822:Mark members as static",
        Justification = "Instance member so the evaluator can be injected as a service.")]
    public async ValueTask<EvaluationResult> EvaluateAsync(
        Node root, EvaluationMode mode, IRuleInvoker invoker, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(invoker);

        var trace = new List<TraceEntry>();
        var decision = await EvaluateNodeAsync(root, RootPath, invoker, trace, ct).ConfigureAwait(false);
        return new EvaluationResult(decision, trace.AsReadOnly());
    }

    private static async ValueTask<bool> EvaluateNodeAsync(
        Node node, string path, IRuleInvoker invoker, List<TraceEntry> trace, CancellationToken ct)
    {
        switch (node)
        {
            case RuleNode rule:
                var outcome = await invoker.InvokeAsync(rule, ct).ConfigureAwait(false);
                trace.Add(new TraceEntry(path, rule.RuleId, ToResult(outcome.IsSatisfied), outcome.Reason));
                return outcome.IsSatisfied;

            case GroupNode group:
                // A group is listed before its children, but its result is only known after them.
                var slot = trace.Count;
                trace.Add(null!);
                var satisfied = await EvaluateGroupAsync(group, path, invoker, trace, ct).ConfigureAwait(false);
                trace[slot] = new TraceEntry(path, NameOf(group.Operator), ToResult(satisfied));
                return satisfied;

            default:
                throw new InvalidOperationException($"Unsupported node type '{node.GetType().Name}'.");
        }
    }

    private static async ValueTask<bool> EvaluateGroupAsync(
        GroupNode group, string path, IRuleInvoker invoker, List<TraceEntry> trace, CancellationToken ct)
    {
        var trueCount = 0;
        foreach (var child in group.Children)
        {
            if (await EvaluateNodeAsync(child, ChildPath(path, child), invoker, trace, ct).ConfigureAwait(false))
            {
                trueCount++;
            }
        }

        return group.Operator switch
        {
            LogicalOperator.And => trueCount == group.Children.Count,
            LogicalOperator.Or => trueCount > 0,
            LogicalOperator.Xor => trueCount == 1,
            LogicalOperator.Not => trueCount == 0,
            _ => throw new InvalidOperationException($"Unsupported operator '{group.Operator}'."),
        };
    }

    private static string ChildPath(string parentPath, Node child)
    {
        var order = child.Order.ToString(CultureInfo.InvariantCulture);
        return parentPath == RootPath ? RootPath + order : $"{parentPath}/{order}";
    }

    private static string NameOf(LogicalOperator logicalOperator) => logicalOperator switch
    {
        LogicalOperator.And => "and",
        LogicalOperator.Or => "or",
        LogicalOperator.Xor => "xor",
        LogicalOperator.Not => "not",
        _ => throw new InvalidOperationException($"Unsupported operator '{logicalOperator}'."),
    };

    private static TraceResult ToResult(bool satisfied) =>
        satisfied ? TraceResult.Satisfied : TraceResult.NotSatisfied;
}
