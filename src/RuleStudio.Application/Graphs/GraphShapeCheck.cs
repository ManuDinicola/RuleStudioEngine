using System.Globalization;
using System.Text.Json;
using RuleStudio.Domain;

namespace RuleStudio.Application.Graphs;

/// <summary>
/// Finds what makes a canvas graph malformed, so that it cannot be saved: missing members, unknown node types or
/// operators, duplicate ids, edges to missing nodes, a missing or extra decision, too many nodes or edges. A
/// half-built graph (unconnected nodes, a gate without inputs) is well formed.
/// </summary>
public static class GraphShapeCheck
{
    /// <summary>The largest number of nodes in a graph.</summary>
    public const int MaxNodes = 1000;

    /// <summary>The largest number of edges in a graph.</summary>
    public const int MaxEdges = 1000;

    /// <summary>The longest node or edge id, as for engine node ids.</summary>
    public const int MaxIdLength = 64;

    /// <summary>The largest number of problems reported for one graph; later ones are dropped.</summary>
    public const int MaxProblems = 100;

    /// <summary>
    /// Checks the shape of a graph. All problems are reported together, up to <see cref="MaxProblems"/>. Text members
    /// must not contain U+0000 or unpaired surrogates; parameters must also have unique member names and be nested
    /// at most 32 levels, so that the expression built from them can be copied and written.
    /// </summary>
    /// <param name="graph">The graph, as deserialized. Its members may be null despite their annotations.</param>
    /// <returns><c>definition-invalid</c> errors whose message starts with the JSON location; empty when well formed.</returns>
    public static IReadOnlyList<Problem> Check(CanvasGraph graph)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var problems = new List<Problem>();

        if (graph.SchemaVersion != CanvasGraph.CurrentSchemaVersion)
        {
            Add(problems, null, "schemaVersion", string.Create(
                CultureInfo.InvariantCulture,
                $"{graph.SchemaVersion} is not supported; use {CanvasGraph.CurrentSchemaVersion}"));
        }

        CheckText(problems, null, "contextSchema", graph.ContextSchema);

        if (!EvaluationModes.IsValid(graph.EvaluationMode))
        {
            Add(problems, null, "evaluationMode", $"must be '{EvaluationModes.ShortCircuit}' or '{EvaluationModes.Full}'");
        }

        var nodesUsable = CheckCount(problems, graph.Nodes, "nodes", MaxNodes);
        var edgesUsable = CheckCount(problems, graph.Edges, "edges", MaxEdges);
        if (nodesUsable)
        {
            var nodeIds = CheckNodes(problems, graph.Nodes);
            if (edgesUsable)
            {
                CheckEdges(problems, graph.Edges, nodeIds);
            }
        }

        return problems;
    }

    private static bool CheckCount<T>(List<Problem> problems, IReadOnlyList<T>? items, string name, int max)
    {
        if (items is null)
        {
            Add(problems, null, name, "is required");
            return false;
        }

        if (items.Count > max)
        {
            Add(problems, null, name, string.Create(
                CultureInfo.InvariantCulture,
                $"a graph has at most {max} {name} but this one has {items.Count}"));
            return false;
        }

        return true;
    }

    private static HashSet<string> CheckNodes(List<Problem> problems, IReadOnlyList<GraphNode> nodes)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var decisions = 0;
        for (var i = 0; i < nodes.Count; i++)
        {
            var location = Index("nodes", i);
            var node = nodes[i];
            if (node is null)
            {
                Add(problems, null, location, "is required");
                continue;
            }

            string? nodeId = null;
            if (!IsValidId(node.Id))
            {
                Add(problems, null, location + ".id", IdRule);
            }
            else if (!ids.Add(node.Id))
            {
                Add(problems, node.Id, location + ".id", $"'{node.Id}' is used by another node");
            }
            else
            {
                nodeId = node.Id;
            }

            CheckPosition(problems, nodeId, location, node.Position);
            CheckUnusedMembers(problems, nodeId, location, node);
            if (node.Type is not null && !JsonInput.IsCleanText(node.Type))
            {
                Add(problems, nodeId, location + ".type", JsonInput.BadText);
                continue;
            }

            switch (node.Type)
            {
                case null:
                    Add(problems, nodeId, location + ".type", "is required");
                    break;
                case GraphNodeTypes.Decision:
                    decisions++;
                    if (node.Id is not null && node.Id != CanvasGraph.DecisionNodeId)
                    {
                        Add(problems, nodeId, location + ".id", $"the decision node must have the id '{CanvasGraph.DecisionNodeId}'");
                    }

                    break;
                case GraphNodeTypes.Gate:
                    CheckOperator(problems, nodeId, location, node.Operator);
                    break;
                case GraphNodeTypes.Condition:
                    CheckCondition(problems, nodeId, location, node.Condition);
                    break;
                case GraphNodeTypes.CodeRule:
                    CheckCodeRule(problems, nodeId, location, node);
                    break;
                default:
                    Add(problems, nodeId, location + ".type", $"'{JsonInput.Echo(node.Type)}' is not a node type");
                    break;
            }
        }

        if (decisions != 1)
        {
            Add(problems, null, "nodes", string.Create(
                CultureInfo.InvariantCulture,
                $"a graph needs exactly one decision node but this one has {decisions}"));
        }

        return ids;
    }

    // Members the node's type does not use are ignored by the builder, but they are stored and written with the
    // graph, so their text and content must be safe too. The members the type uses are checked by its own checks.
    private static void CheckUnusedMembers(List<Problem> problems, string? nodeId, string location, GraphNode node)
    {
        if (node.Type != GraphNodeTypes.Gate && node.Operator is { } op && !JsonInput.IsCleanText(op))
        {
            Add(problems, nodeId, location + ".operator", JsonInput.BadText);
        }

        if (node.Type != GraphNodeTypes.CodeRule && node.Rule is { } rule && !JsonInput.IsCleanText(rule))
        {
            Add(problems, nodeId, location + ".rule", JsonInput.BadText);
        }

        if (node.Type != GraphNodeTypes.Condition && node.Condition?.Id is { } conditionId && !JsonInput.IsCleanText(conditionId))
        {
            Add(problems, nodeId, location + ".condition.id", JsonInput.BadText);
        }

        if (node.Type != GraphNodeTypes.CodeRule && node.Parameters is { } parameters && JsonInput.ContentProblem(parameters) is { } problem)
        {
            Add(problems, nodeId, location + ".parameters", problem);
        }
    }

    private static void CheckPosition(List<Problem> problems, string? nodeId, string location, GraphPosition? position)
    {
        if (position is null)
        {
            Add(problems, nodeId, location + ".position", "is required");
        }
        else if (!double.IsFinite(position.X) || !double.IsFinite(position.Y))
        {
            Add(problems, nodeId, location + ".position", "x and y must be finite numbers");
        }
    }

    private static void CheckOperator(List<Problem> problems, string? nodeId, string location, string? op)
    {
        if (op is null)
        {
            Add(problems, nodeId, location + ".operator", "is required");
        }
        else if (!GateOperators.IsValid(op))
        {
            Add(problems, nodeId, location + ".operator", $"'{JsonInput.Echo(op)}' is not a gate operator");
        }
    }

    private static void CheckCondition(List<Problem> problems, string? nodeId, string location, ConditionRef? condition)
    {
        if (condition is null)
        {
            Add(problems, nodeId, location + ".condition", "is required");
            return;
        }

        if (condition.Id is null)
        {
            Add(problems, nodeId, location + ".condition.id", "is required");
        }
        else if (!Slug.IsValid(condition.Id))
        {
            Add(problems, nodeId, location + ".condition.id", $"'{JsonInput.Echo(condition.Id)}' is not a valid condition id");
        }

        if (condition.Version < 1)
        {
            Add(problems, nodeId, location + ".condition.version", "must be 1 or more");
        }
    }

    private static void CheckCodeRule(List<Problem> problems, string? nodeId, string location, GraphNode node)
    {
        CheckText(problems, nodeId, location + ".rule", node.Rule);
        if (node.Parameters is not { } parameters)
        {
            return;
        }

        if (parameters.ValueKind != JsonValueKind.Object)
        {
            Add(problems, nodeId, location + ".parameters", "must be a JSON object");
        }
        else if (JsonInput.ContentProblem(parameters) is { } problem)
        {
            Add(problems, nodeId, location + ".parameters", problem);
        }
    }

    private static void CheckEdges(List<Problem> problems, IReadOnlyList<GraphEdge> edges, HashSet<string> nodeIds)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < edges.Count; i++)
        {
            var location = Index("edges", i);
            var edge = edges[i];
            if (edge is null)
            {
                Add(problems, null, location, "is required");
                continue;
            }

            if (!IsValidId(edge.Id))
            {
                Add(problems, null, location + ".id", IdRule);
            }
            else if (!ids.Add(edge.Id))
            {
                Add(problems, null, location + ".id", $"'{edge.Id}' is used by another edge");
            }

            CheckEnd(problems, location + ".source", edge.Source, nodeIds);
            CheckEnd(problems, location + ".target", edge.Target, nodeIds);
        }
    }

    private static void CheckEnd(List<Problem> problems, string location, string? nodeId, HashSet<string> nodeIds)
    {
        if (string.IsNullOrEmpty(nodeId))
        {
            Add(problems, null, location, "is required");
        }
        else if (!nodeIds.Contains(nodeId))
        {
            Add(problems, null, location, $"no node has the id '{JsonInput.Echo(nodeId)}'");
        }
    }

    private static readonly string IdRule =
        string.Create(CultureInfo.InvariantCulture, $"must be 1 to {MaxIdLength} characters and not blank");

    private static bool IsValidId(string? id) =>
        !string.IsNullOrWhiteSpace(id) && id.Length <= MaxIdLength && JsonInput.IsCleanText(id);

    private static void CheckText(List<Problem> problems, string? nodeId, string location, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            Add(problems, nodeId, location, "is required");
        }
        else if (!JsonInput.IsCleanText(value))
        {
            Add(problems, nodeId, location, JsonInput.BadText);
        }
    }

    private static string Index(string name, int index) => string.Create(CultureInfo.InvariantCulture, $"{name}[{index}]");

    private static void Add(List<Problem> problems, string? nodeId, string location, string message)
    {
        if (problems.Count < MaxProblems)
        {
            problems.Add(new Problem(ProblemCodes.DefinitionInvalid, ProblemSeverities.Error, JsonInput.NodeIdOrNull(nodeId), $"{location}: {message}"));
        }
    }
}
