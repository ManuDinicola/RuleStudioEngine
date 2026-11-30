using System.Globalization;
using RulesEngine.Application.Conditions;
using RulesEngine.Application.Contexts;
using RulesEngine.Application.Definitions;
using RulesEngine.Application.Ports.Driven;
using RulesEngine.Application.Rules;
using RulesEngine.Domain;

namespace RulesEngine.Application.Validation;

/// <summary>
/// Validates an expression definition and builds its tree. Thread-safe; it keeps the fields of each context schema
/// it has seen.
/// </summary>
/// <param name="registry">The rules an expression may use.</param>
/// <param name="binder">Binds the parameters of rule nodes.</param>
/// <param name="schemas">Exports the context schemas that condition nodes are checked against.</param>
public sealed class ExpressionValidator(IRuleRegistry registry, IParameterBinder binder, IRuleSchemaProvider schemas)
{
    private readonly ConditionCompiler _conditions = new(schemas);

    /// <summary>
    /// Checks the whole definition and reports every problem together. An expression over the node limit gets only
    /// that error.
    /// </summary>
    /// <param name="root">The definition.</param>
    /// <param name="schema">
    /// The context schema the expression is written against, which every rule must read and every condition is checked
    /// against. Null when it is not known: the caller must then report that, and everything that does not depend on it
    /// is still checked. A condition is then never built, so the result has no tree.
    /// </param>
    /// <param name="limits">The size limits.</param>
    public ExpressionValidation Validate(NodeDefinition root, ContextSchemaDescriptor? schema, ExpressionLimits limits)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(limits);

        var nodeCount = Count(root);
        if (nodeCount > limits.MaxNodes)
        {
            // Nothing else is checked, so that an oversized expression cannot produce thousands of errors.
            return new ExpressionValidation(null,
            [
                new ValidationError(root.Location, string.Create(
                    CultureInfo.InvariantCulture,
                    $"the expression has {nodeCount} nodes; the maximum is {limits.MaxNodes}"))
                {
                    Code = ValidationCodes.LimitsExceeded,
                    NodeId = root.Id,
                },
            ])
            {
                IsOverNodeLimit = true,
            };
        }

        var run = new Run(schema, limits, [], new HashSet<string>(StringComparer.Ordinal));

        // The root has no siblings, so its order means nothing.
        var tree = Build(root, order: 0, depth: 1, run);

        return new ExpressionValidation(run.Errors.Count == 0 ? tree : null, run.Errors);
    }

    // Iterative, so that counting never depends on how deep the definition is.
    private static int Count(NodeDefinition root)
    {
        var count = 0;
        var pending = new Stack<NodeDefinition>([root]);
        while (pending.TryPop(out var node))
        {
            count++;
            if (node is GroupDefinition { Children: { } children })
            {
                foreach (var child in children)
                {
                    pending.Push(child);
                }
            }
        }

        return count;
    }

    /// <summary>Returns null when the node, or anything below it, cannot be built.</summary>
    private Node? Build(NodeDefinition definition, int order, int depth, Run run)
    {
        CheckId(definition, run);

        if (depth > run.Limits.MaxDepth)
        {
            if (!run.DepthReported)
            {
                run.DepthReported = true;
                run.Errors.Add(Error(
                    definition,
                    definition.Location,
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"the expression is deeper than the maximum depth of {run.Limits.MaxDepth}"),
                    ValidationCodes.LimitsExceeded));
            }

            return null;
        }

        Node? node = definition switch
        {
            RuleDefinition rule => BuildRule(rule, order, run),
            GroupDefinition group => BuildGroup(group, order, depth, run),
            ConditionDefinition condition => _conditions.Compile(condition, order, run.Schema, run.Errors),
            _ => null,
        };

        return node is null ? null : node with { Id = definition.Id };
    }

    private static void CheckId(NodeDefinition definition, Run run)
    {
        if (definition.Id is { } id && !run.Ids.Add(id))
        {
            run.Errors.Add(Error(
                definition,
                $"{definition.Location}.id",
                $"'{id}' is already used by another node",
                ValidationCodes.NodeIdDuplicate));
        }
    }

    private static ValidationError Error(
        NodeDefinition node, string location, string message, string code = ValidationCodes.DefinitionInvalid) =>
        new(location, message) { Code = code, NodeId = node.Id };

    private RuleNode? BuildRule(RuleDefinition definition, int order, Run run)
    {
        if (definition.RuleId is null)
        {
            return null;
        }

        if (!registry.TryGet(definition.RuleId, out var rule))
        {
            run.Errors.Add(Error(
                definition,
                $"{definition.Location}.rule",
                $"unknown rule '{definition.RuleId}'",
                ValidationCodes.RuleUnknown));
            return null;
        }

        var readsSchema = CheckInput(definition, rule, run);

        var binding = binder.Bind(rule, definition.Parameters);
        run.Errors.AddRange(binding.Errors.Select(message => Error(
            definition, $"{definition.Location}.parameters", message, ValidationCodes.ParametersInvalid)));

        return readsSchema && binding.Value is { } parameters ? new RuleNode(order, rule.Id, parameters) : null;
    }

    private static bool CheckInput(RuleDefinition definition, RuleDescriptor rule, Run run)
    {
        if (run.Schema is not { } schema || rule.InputType == schema.ClrType)
        {
            return true;
        }

        run.Errors.Add(Error(
            definition,
            $"{definition.Location}.rule",
            $"rule '{rule.Id}' reads context schema '{rule.ContextSchemaId}', not '{schema.Id}'",
            ValidationCodes.RuleInputMismatch));
        return false;
    }

    private GroupNode? BuildGroup(GroupDefinition definition, int order, int depth, Run run)
    {
        if (definition.Children is not { } children)
        {
            return null;
        }

        var buildable = CheckChildCount(definition, children.Count, run) & CheckOrders(children, run);

        var nodes = new List<Node>(children.Count);
        foreach (var child in children)
        {
            // Every child is visited, so that all errors below it are reported too.
            if (Build(child, child.Order ?? 0, depth + 1, run) is { } node)
            {
                nodes.Add(node);
            }
        }

        return buildable && nodes.Count == children.Count ? new GroupNode(order, definition.Operator, nodes) : null;
    }

    private static bool CheckChildCount(GroupDefinition definition, int count, Run run)
    {
        var isNot = definition.Operator == LogicalOperator.Not;
        if (isNot ? count == 1 : count >= 2)
        {
            return true;
        }

        var name = definition.Operator switch
        {
            LogicalOperator.And => "and",
            LogicalOperator.Or => "or",
            LogicalOperator.Xor => "xor",
            _ => "not",
        };
        var needed = isNot ? "exactly 1 child" : "at least 2 children";
        run.Errors.Add(Error(
            definition,
            $"{definition.Location}.children",
            string.Create(CultureInfo.InvariantCulture, $"'{name}' needs {needed} but has {count}"),
            isNot ? ValidationCodes.NotSingleInput : ValidationCodes.GateMinInputs));
        return false;
    }

    private static bool CheckOrders(IReadOnlyList<NodeDefinition> children, Run run)
    {
        var used = new HashSet<int>();
        var valid = true;

        foreach (var child in children)
        {
            if (child.Order is not { } order)
            {
                valid = false;
                if (!child.OrderIsUnreadable)
                {
                    run.Errors.Add(Error(child, $"{child.Location}.order", "is required"));
                }
            }
            else if (!used.Add(order))
            {
                valid = false;
                run.Errors.Add(Error(
                    child,
                    $"{child.Location}.order",
                    string.Create(CultureInfo.InvariantCulture, $"{order} is already used by a sibling")));
            }
        }

        return valid;
    }

    private sealed class Run(
        ContextSchemaDescriptor? schema, ExpressionLimits limits, List<ValidationError> errors, HashSet<string> ids)
    {
        public ContextSchemaDescriptor? Schema { get; } = schema;

        public HashSet<string> Ids { get; } = ids;

        public ExpressionLimits Limits { get; } = limits;

        public List<ValidationError> Errors { get; } = errors;

        public bool DepthReported { get; set; }
    }
}
