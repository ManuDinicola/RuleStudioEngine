using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace RulesEngine.Domain;

/// <summary>Evaluates an expression tree. Stateless and thread-safe.</summary>
public sealed class ExpressionEvaluator
{
    private const string RootPath = "/";

    /// <summary>
    /// Evaluates <paramref name="root"/> depth-first, siblings in ascending order. In
    /// <see cref="EvaluationMode.ShortCircuit"/> mode, nodes that cannot change a group's result are not
    /// invoked and are traced as <see cref="TraceResult.Skipped"/>.
    /// </summary>
    /// <exception cref="RuleFailedException">A rule threw. No partial result is returned.</exception>
    /// <remarks>
    /// Conditions are evaluated through <see cref="IRuleInvoker.EvaluateCondition"/> and never throw.
    /// </remarks>
    /// <exception cref="OperationCanceledException"><paramref name="ct"/> was cancelled.</exception>
    [SuppressMessage("Performance", "CA1822:Mark members as static",
        Justification = "Instance member so the evaluator can be injected as a service.")]
    public async ValueTask<EvaluationResult> EvaluateAsync(
        Node root, EvaluationMode mode, IRuleInvoker invoker, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(invoker);

        var run = new Run(mode, invoker, []);
        var decision = await EvaluateNodeAsync(root, RootPath, run, ct).ConfigureAwait(false);
        return new EvaluationResult(decision, run.Trace.AsReadOnly());
    }

    private static async ValueTask<bool> EvaluateNodeAsync(Node node, string path, Run run, CancellationToken ct)
    {
        switch (node)
        {
            case RuleNode rule:
                var outcome = await InvokeRuleAsync(rule, path, run.Invoker, ct).ConfigureAwait(false);
                run.Trace.Add(new TraceEntry(path, rule.RuleId, ToResult(outcome.IsSatisfied), outcome.Reason)
                {
                    NodeId = rule.Id,
                });
                return outcome.IsSatisfied;

            case ConditionNode condition:
                ct.ThrowIfCancellationRequested();
                var result = run.Invoker.EvaluateCondition(condition);
                run.Trace.Add(new TraceEntry(path, condition.Name, ToResult(result.IsSatisfied), result.Reason)
                {
                    NodeId = condition.Id,
                });
                return result.IsSatisfied;

            case GroupNode group:
                // A group is listed before its children, but its result is only known after them.
                var slot = run.Trace.Count;
                run.Trace.Add(null!);
                var satisfied = await EvaluateGroupAsync(group, path, run, ct).ConfigureAwait(false);
                run.Trace[slot] = new TraceEntry(path, NameOf(group.Operator), ToResult(satisfied))
                {
                    NodeId = group.Id,
                };
                return satisfied;

            default:
                throw Unsupported(node);
        }
    }

    private static async ValueTask<RuleOutcome> InvokeRuleAsync(
        RuleNode rule, string path, IRuleInvoker invoker, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        try
        {
            return await invoker.InvokeAsync(rule, ct).ConfigureAwait(false);
        }
        catch (Exception exception)
            when (!(exception is OperationCanceledException && ct.IsCancellationRequested))
        {
            throw new RuleFailedException(rule.RuleId, path, exception, rule.Id);
        }
    }

    private static async ValueTask<bool> EvaluateGroupAsync(
        GroupNode group, string path, Run run, CancellationToken ct)
    {
        var trueCount = 0;
        var falseCount = 0;
        var decided = false;

        foreach (var child in group.Children)
        {
            var childPath = ChildPath(path, child);
            if (decided)
            {
                Skip(child, childPath, run.Trace);
                continue;
            }

            if (await EvaluateNodeAsync(child, childPath, run, ct).ConfigureAwait(false))
            {
                trueCount++;
            }
            else
            {
                falseCount++;
            }

            decided = run.Mode == EvaluationMode.ShortCircuit
                && IsDecided(group.Operator, trueCount, falseCount);
        }

        return group.Operator switch
        {
            LogicalOperator.And => falseCount == 0,
            LogicalOperator.Or => trueCount > 0,
            LogicalOperator.Xor => trueCount == 1,
            LogicalOperator.Not => trueCount == 0,
            _ => throw Unsupported(group.Operator),
        };
    }

    private static bool IsDecided(LogicalOperator logicalOperator, int trueCount, int falseCount) =>
        logicalOperator switch
        {
            LogicalOperator.And => falseCount > 0,
            LogicalOperator.Or => trueCount > 0,
            LogicalOperator.Xor => trueCount > 1,
            LogicalOperator.Not => false,
            _ => throw Unsupported(logicalOperator),
        };

    private static void Skip(Node node, string path, List<TraceEntry> trace)
    {
        switch (node)
        {
            case RuleNode rule:
                trace.Add(new TraceEntry(path, rule.RuleId, TraceResult.Skipped) { NodeId = rule.Id });
                break;

            case ConditionNode condition:
                trace.Add(new TraceEntry(path, condition.Name, TraceResult.Skipped) { NodeId = condition.Id });
                break;

            case GroupNode group:
                trace.Add(new TraceEntry(path, NameOf(group.Operator), TraceResult.Skipped) { NodeId = group.Id });
                foreach (var child in group.Children)
                {
                    Skip(child, ChildPath(path, child), trace);
                }

                break;

            default:
                throw Unsupported(node);
        }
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
        _ => throw Unsupported(logicalOperator),
    };

    private static TraceResult ToResult(bool satisfied) =>
        satisfied ? TraceResult.Satisfied : TraceResult.NotSatisfied;

    private static InvalidOperationException Unsupported(Node node) =>
        new($"Unsupported node type '{node.GetType().Name}'.");

    private static InvalidOperationException Unsupported(LogicalOperator logicalOperator) =>
        new($"Unsupported operator '{logicalOperator}'.");

    private sealed record Run(EvaluationMode Mode, IRuleInvoker Invoker, List<TraceEntry> Trace);
}
