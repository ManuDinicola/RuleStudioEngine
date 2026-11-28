using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using RuleStudio.Domain;

namespace RuleStudio.Application.Graphs;

/// <summary>
/// Converts a canvas graph into the engine expression (SPEC 2 section 10): from the decision's input through the
/// edges, children sorted by edge order and renumbered 10, 20, 30, node ids copied, each condition's pinned version
/// inlined. Nodes not connected to the decision are left out.
/// </summary>
public static class ExpressionBuilder
{
    /// <summary>Builds the expression of a graph.</summary>
    /// <param name="graph">The graph to convert.</param>
    /// <param name="conditions">Finds a pinned condition version; <see langword="null"/> when it does not exist.</param>
    /// <returns>
    /// The expression, or the problems that prevent it: the shape problems of a malformed graph, the structural
    /// errors of the nodes connected to the decision (<see cref="StructuralValidator"/>), and a
    /// <c>condition-unknown</c> error for each missing condition version. Problems of detached nodes are ignored.
    /// </returns>
    public static ExpressionBuildResult Build(CanvasGraph graph, Func<ConditionRef, ConditionDefinition?> conditions)
    {
        ArgumentNullException.ThrowIfNull(conditions);
        var shape = GraphShapeCheck.Check(graph);
        if (shape.Count > 0)
        {
            return new ExpressionBuildResult(null, shape);
        }

        var map = new GraphMap(graph);
        var attached = map.Attached();
        var problems = StructuralValidator.Validate(map)
            .Where(p => attached[map.IndexOf(p.NodeId!)])
            .ToList();
        if (problems.Count > 0)
        {
            return new ExpressionBuildResult(null, problems);
        }

        // The attached nodes now form a tree: the decision has one input, and no attached node has two outputs.
        var rootIndex = map.IndexOf(map.Inputs[map.Decision][0].Source);
        var root = Create(map.Nodes[rootIndex], null, conditions, problems);
        var pending = new Stack<(int Index, JsonObject Json)>([(rootIndex, root)]);
        while (pending.TryPop(out var current))
        {
            if (current.Json["children"] is not JsonArray children)
            {
                continue;
            }

            var order = 0;
            foreach (var edge in map.Inputs[current.Index].OrderBy(e => e.Order ?? int.MaxValue))
            {
                order += 10;
                var index = map.IndexOf(edge.Source);
                var child = Create(map.Nodes[index], order, conditions, problems);
                children.Add(child);
                pending.Push((index, child));
            }
        }

        return problems.Count > 0 ? new ExpressionBuildResult(null, problems) : new ExpressionBuildResult(root, []);
    }

    private static JsonObject Create(
        GraphNode node, int? order, Func<ConditionRef, ConditionDefinition?> conditions, List<Problem> problems)
    {
        var kind = node.Type switch
        {
            GraphNodeTypes.Gate => node.Operator!,
            GraphNodeTypes.Condition => "condition",
            _ => "rule",
        };
        var json = new JsonObject { ["id"] = node.Id, ["kind"] = kind };
        if (order is not null)
        {
            json["order"] = order;
        }

        switch (node.Type)
        {
            case GraphNodeTypes.Gate:
                json["children"] = new JsonArray();
                break;
            case GraphNodeTypes.Condition:
                var reference = node.Condition!;
                var definition = conditions(reference);
                if (definition is null)
                {
                    problems.Add(new Problem(
                        ProblemCodes.ConditionUnknown,
                        ProblemSeverities.Error,
                        node.Id,
                        string.Create(CultureInfo.InvariantCulture, $"Condition '{reference.Id}' has no version {reference.Version}.")));
                    break;
                }

                json["condition"] = new JsonObject
                {
                    ["id"] = reference.Id,
                    ["version"] = reference.Version,
                    ["match"] = definition.Match,
                    ["clauses"] = Copy(definition.Clauses),
                };
                break;
            default:
                json["rule"] = node.Rule;
                if (node.Parameters is { } parameters)
                {
                    json["parameters"] = Copy(parameters);
                }

                break;
        }

        return json;
    }

    private static JsonNode? Copy(JsonElement element) => JsonNode.Parse(element.GetRawText());
}
