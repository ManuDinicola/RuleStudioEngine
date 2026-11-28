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
/// <remarks>
/// Contract: an expression returned by <see cref="Build"/> has at most <see cref="MaxLevels"/> levels of nodes, and
/// parameters and clauses nest at most 32 levels, so it is at most 232 JSON levels deep. Write it with
/// <see cref="SerializerOptions"/> (or <c>JsonNode.ToJsonString</c>), and read it back with a max depth of 256; the
/// default serializer depth of 64 fails from about 32 levels of nodes.
/// </remarks>
public static class ExpressionBuilder
{
    /// <summary>The most levels of nodes in a built expression; the root is level 1.</summary>
    public const int MaxLevels = 100;

    /// <summary>The JSON depth that any built expression, also inside a request body, stays under.</summary>
    public const int MaxJsonDepth = 256;

    /// <summary>Web serializer options with <see cref="MaxJsonDepth"/>, for writing built expressions. Read-only.</summary>
    public static JsonSerializerOptions SerializerOptions { get; } = CreateOptions();

    /// <summary>Builds the expression of a graph.</summary>
    /// <param name="graph">The graph to convert.</param>
    /// <param name="conditions">Finds a pinned condition version; <see langword="null"/> when it does not exist.</param>
    /// <returns>
    /// The expression, or the problems that prevent it: the shape problems of a malformed graph, the structural
    /// errors of the nodes connected to the decision (<see cref="StructuralValidator"/>), and a
    /// <c>condition-unknown</c> error for each missing condition version, a <c>definition-invalid</c> error for a
    /// condition definition that cannot be copied safely, and a <c>limits-exceeded</c> error when the tree is deeper
    /// than <see cref="MaxLevels"/>. Problems of detached nodes are ignored.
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
        var pending = new Stack<(int Index, JsonObject Json, int Level)>([(rootIndex, root, 1)]);
        while (pending.TryPop(out var current))
        {
            if (current.Json["children"] is not JsonArray children)
            {
                continue;
            }

            if (current.Level == MaxLevels)
            {
                var deep = map.Nodes[map.IndexOf(map.Inputs[current.Index][0].Source)];
                problems.Add(new Problem(
                    ProblemCodes.LimitsExceeded,
                    ProblemSeverities.Error,
                    deep.Id,
                    string.Create(CultureInfo.InvariantCulture, $"The expression is deeper than {MaxLevels} levels.")));
                return new ExpressionBuildResult(null, problems);
            }

            var order = 0;
            foreach (var edge in map.Inputs[current.Index].OrderBy(e => e.Order ?? int.MaxValue))
            {
                order += 10;
                var index = map.IndexOf(edge.Source);
                var child = Create(map.Nodes[index], order, conditions, problems);
                children.Add(child);
                pending.Push((index, child, current.Level + 1));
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

                if (DefinitionProblem(definition) is { } problem)
                {
                    problems.Add(new Problem(
                        ProblemCodes.DefinitionInvalid,
                        ProblemSeverities.Error,
                        node.Id,
                        $"Condition '{reference.Id}' version {reference.Version.ToString(CultureInfo.InvariantCulture)} cannot be used: its {problem}."));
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

    private static string? DefinitionProblem(ConditionDefinition definition)
    {
        if (definition.Match is null || !JsonInput.IsCleanText(definition.Match))
        {
            return "match " + JsonInput.BadText;
        }

        if (definition.Clauses.ValueKind != JsonValueKind.Array)
        {
            return "clauses are not an array";
        }

        return JsonInput.ContentProblem(definition.Clauses) is { } problem ? "clauses " + problem : null;
    }

    // The content was checked (at most 32 levels, decodable, unique names), so parsing cannot fail.
    private static JsonNode? Copy(JsonElement element) => JsonNode.Parse(element.GetRawText());

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerOptions.Web) { MaxDepth = MaxJsonDepth };
        options.MakeReadOnly(populateMissingResolver: true);
        return options;
    }
}
