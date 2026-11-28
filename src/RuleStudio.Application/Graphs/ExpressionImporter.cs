using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using RuleStudio.Domain;

namespace RuleStudio.Application.Graphs;

/// <summary>
/// Builds a canvas graph from a SPEC 1 rule-set definition (SPEC 2 section 10). Node ids are copied, missing ones are
/// generated (<c>n-</c> and 8 random characters), every position is (0, 0) so the editor lays the graph out, and
/// condition nodes pin the <c>{ id, version }</c> of their inline definition. Only what is needed to build the graph
/// is checked here; the engine validates the rules, conditions and gate inputs.
/// </summary>
public static class ExpressionImporter
{
    private const string IdCharacters = "abcdefghijklmnopqrstuvwxyz0123456789";

    private static readonly string[] Kinds = ["rule", "condition", GateOperators.And, GateOperators.Or, GateOperators.Xor, GateOperators.Not];

    /// <summary>Imports a rule-set definition.</summary>
    /// <param name="definition">
    /// The definition: <c>contextSchema</c>, <c>evaluationMode</c> (default <c>ShortCircuit</c>) and
    /// <c>expression</c> are read; other members are ignored.
    /// </param>
    /// <returns>
    /// The graph and the inline condition definitions, or <c>definition-invalid</c> problems whose message starts with
    /// the JSON location (or with the graph location, for a problem found by <see cref="GraphShapeCheck"/>).
    /// </returns>
    public static ImportResult Import(JsonElement definition)
    {
        var problems = new List<Problem>();
        if (definition.ValueKind != JsonValueKind.Object)
        {
            return Failed(problems, null, "definition", "must be a JSON object");
        }

        var contextSchema = definition.TryGetProperty("contextSchema", out var schema) && schema.ValueKind == JsonValueKind.String
            ? schema.GetString()
            : null;
        if (string.IsNullOrWhiteSpace(contextSchema))
        {
            Add(problems, null, "contextSchema", "must be a non-empty string");
        }

        var mode = EvaluationModes.ShortCircuit;
        if (definition.TryGetProperty("evaluationMode", out var modeElement))
        {
            mode = modeElement.ValueKind == JsonValueKind.String ? modeElement.GetString()! : string.Empty;
            if (!EvaluationModes.IsValid(mode))
            {
                Add(problems, null, "evaluationMode", $"must be '{EvaluationModes.ShortCircuit}' or '{EvaluationModes.Full}'");
            }
        }

        if (!definition.TryGetProperty("expression", out var expression) || expression.ValueKind != JsonValueKind.Object)
        {
            return Failed(problems, null, "expression", "must be a JSON object");
        }

        var walk = new Walk(problems);
        walk.Run(expression);
        if (problems.Count > 0)
        {
            return new ImportResult(null, new Dictionary<ConditionRef, ConditionDefinition>(), problems);
        }

        var graph = walk.ToGraph(contextSchema!, mode);
        var shape = GraphShapeCheck.Check(graph);
        return shape.Count > 0
            ? new ImportResult(null, new Dictionary<ConditionRef, ConditionDefinition>(), shape)
            : new ImportResult(graph, walk.Conditions, []);
    }

    private static ImportResult Failed(List<Problem> problems, string? nodeId, string location, string message)
    {
        Add(problems, nodeId, location, message);
        return new ImportResult(null, new Dictionary<ConditionRef, ConditionDefinition>(), problems);
    }

    private static void Add(List<Problem> problems, string? nodeId, string location, string message) =>
        problems.Add(new Problem(ProblemCodes.DefinitionInvalid, ProblemSeverities.Error, nodeId, $"{location}: {message}"));

    /// <summary>An expression node read so far: its graph node without an id yet, and the edge to its parent.</summary>
    private sealed record Entry(string? Id, GraphNode Node, int Parent, int? Order);

    private sealed class Walk(List<Problem> problems)
    {
        private readonly List<Entry> _entries = [];

        public Dictionary<ConditionRef, ConditionDefinition> Conditions { get; } = [];

        public void Run(JsonElement root)
        {
            var pending = new Stack<(JsonElement Element, string Location, int Parent, int? Order)>();
            pending.Push((root, "expression", -1, null));
            while (pending.TryPop(out var item))
            {
                if (_entries.Count == GraphShapeCheck.MaxNodes - 1)
                {
                    Add(problems, null, "expression", string.Create(
                        CultureInfo.InvariantCulture,
                        $"a graph has at most {GraphShapeCheck.MaxNodes} nodes, so an expression can have at most {GraphShapeCheck.MaxNodes - 1}"));
                    return;
                }

                var children = Read(item.Element, item.Location, item.Parent, item.Order);
                var parent = _entries.Count - 1;

                // Children are pushed last first, so the node list is in run order.
                for (var i = children.Count - 1; i >= 0; i--)
                {
                    pending.Push((children[i].Element, children[i].Location, parent, children[i].Order));
                }
            }
        }

        public CanvasGraph ToGraph(string contextSchema, string mode)
        {
            var used = new HashSet<string>(_entries.Where(e => e.Id is not null).Select(e => e.Id!), StringComparer.Ordinal)
            {
                CanvasGraph.DecisionNodeId,
            };
            var ids = _entries.Select(e => e.Id ?? NewId("n-", used)).ToList();
            var nodes = new List<GraphNode>(_entries.Count + 1)
            {
                new(CanvasGraph.DecisionNodeId, GraphNodeTypes.Decision, Origin, null, null, null, null),
            };
            nodes.AddRange(_entries.Select((e, i) => e.Node with { Id = ids[i] }));

            var edgeIds = new HashSet<string>(StringComparer.Ordinal);
            var edges = _entries
                .Select((e, i) => new GraphEdge(
                    NewId("e-", edgeIds),
                    ids[i],
                    e.Parent < 0 ? CanvasGraph.DecisionNodeId : ids[e.Parent],
                    e.Order))
                .ToList();
            return new CanvasGraph(CanvasGraph.CurrentSchemaVersion, contextSchema, mode, nodes, edges);
        }

        // Reads one node and returns its children, sorted by order and renumbered 10, 20, 30.
        private List<(JsonElement Element, string Location, int? Order)> Read(JsonElement element, string location, int parent, int? order)
        {
            var noChildren = new List<(JsonElement, string, int?)>();
            if (element.ValueKind != JsonValueKind.Object)
            {
                Add(problems, null, location, "must be a JSON object");
                return noChildren;
            }

            string? id = null;
            if (element.TryGetProperty("id", out var idElement))
            {
                if (idElement.ValueKind == JsonValueKind.String)
                {
                    id = idElement.GetString();
                }
                else
                {
                    Add(problems, null, location + ".id", "must be a string");
                }
            }

            var kind = element.TryGetProperty("kind", out var kindElement) && kindElement.ValueKind == JsonValueKind.String
                ? kindElement.GetString()
                : null;
            GraphNode? node;
            var children = noChildren;
            switch (kind)
            {
                case "rule":
                    node = ReadRule(element, location, id);
                    break;
                case "condition":
                    node = ReadCondition(element, location, id);
                    break;
                case GateOperators.And or GateOperators.Or or GateOperators.Xor or GateOperators.Not:
                    node = new GraphNode(string.Empty, GraphNodeTypes.Gate, Origin, kind, null, null, null);
                    children = ReadChildren(element, location, id);
                    break;
                default:
                    Add(problems, id, location + ".kind", $"must be one of {string.Join(", ", Kinds)}");
                    return noChildren;
            }

            if (node is not null)
            {
                _entries.Add(new Entry(id, node, parent, order));
            }

            return node is null ? noChildren : children;
        }

        private GraphNode? ReadRule(JsonElement element, string location, string? id)
        {
            var rule = element.TryGetProperty("rule", out var ruleElement) && ruleElement.ValueKind == JsonValueKind.String
                ? ruleElement.GetString()
                : null;
            if (string.IsNullOrWhiteSpace(rule))
            {
                Add(problems, id, location + ".rule", "must be a non-empty string");
                return null;
            }

            JsonElement? parameters = null;
            if (element.TryGetProperty("parameters", out var parametersElement))
            {
                if (parametersElement.ValueKind != JsonValueKind.Object)
                {
                    Add(problems, id, location + ".parameters", "must be a JSON object");
                    return null;
                }

                parameters = parametersElement.Clone();
            }

            return new GraphNode(string.Empty, GraphNodeTypes.CodeRule, Origin, null, null, rule, parameters);
        }

        private GraphNode? ReadCondition(JsonElement element, string location, string? id)
        {
            location += ".condition";
            if (!element.TryGetProperty("condition", out var condition) || condition.ValueKind != JsonValueKind.Object)
            {
                Add(problems, id, location, "must be a JSON object");
                return null;
            }

            var count = problems.Count;
            var conditionId = condition.TryGetProperty("id", out var idElement) && idElement.ValueKind == JsonValueKind.String
                ? idElement.GetString()
                : null;
            if (string.IsNullOrEmpty(conditionId))
            {
                Add(problems, id, location + ".id", "must be a non-empty string");
            }

            if (!condition.TryGetProperty("version", out var versionElement)
                || versionElement.ValueKind != JsonValueKind.Number
                || !versionElement.TryGetInt32(out var version))
            {
                Add(problems, id, location + ".version", "must be a whole number");
                version = 0;
            }

            var match = condition.TryGetProperty("match", out var matchElement) && matchElement.ValueKind == JsonValueKind.String
                ? matchElement.GetString()
                : null;
            if (match is null)
            {
                Add(problems, id, location + ".match", "must be a string");
            }

            if (!condition.TryGetProperty("clauses", out var clauses) || clauses.ValueKind != JsonValueKind.Array)
            {
                Add(problems, id, location + ".clauses", "must be an array");
            }

            if (problems.Count > count)
            {
                return null;
            }

            var reference = new ConditionRef(conditionId!, version);
            var definition = new ConditionDefinition(match!, clauses.Clone());
            if (!Conditions.TryAdd(reference, definition))
            {
                var known = Conditions[reference];
                if (known.Match != definition.Match || !JsonElement.DeepEquals(known.Clauses, definition.Clauses))
                {
                    Add(problems, id, location, string.Create(
                        CultureInfo.InvariantCulture,
                        $"'{reference.Id}' version {reference.Version} is defined twice, with different content"));
                    return null;
                }
            }

            return new GraphNode(string.Empty, GraphNodeTypes.Condition, Origin, null, reference, null, null);
        }

        private List<(JsonElement Element, string Location, int? Order)> ReadChildren(JsonElement element, string location, string? id)
        {
            var read = new List<(JsonElement Element, string Location, int Key)>();
            if (!element.TryGetProperty("children", out var children) || children.ValueKind != JsonValueKind.Array)
            {
                Add(problems, id, location + ".children", "must be an array");
                return [];
            }

            var index = 0;
            foreach (var child in children.EnumerateArray())
            {
                var childLocation = string.Create(CultureInfo.InvariantCulture, $"{location}.children[{index++}]");
                var key = int.MaxValue;
                if (child.ValueKind == JsonValueKind.Object && child.TryGetProperty("order", out var order))
                {
                    if (order.ValueKind != JsonValueKind.Number || !order.TryGetInt32(out key))
                    {
                        Add(problems, ChildId(child), childLocation + ".order", "must be a whole number");
                        key = int.MaxValue;
                    }
                }

                read.Add((child, childLocation, key));
            }

            // OrderBy is stable: equal and missing orders keep their place.
            return read
                .OrderBy(c => c.Key)
                .Select((c, i) => (c.Element, c.Location, (int?)((i + 1) * 10)))
                .ToList();
        }

        private static string? ChildId(JsonElement child) =>
            child.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String ? id.GetString() : null;

        private static string NewId(string prefix, HashSet<string> used)
        {
            string id;
            do
            {
                id = prefix + RandomNumberGenerator.GetString(IdCharacters, 8);
            }
            while (!used.Add(id));

            return id;
        }
    }

    private static readonly GraphPosition Origin = new(0, 0);
}
