using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using RuleStudio.Domain;

namespace RuleStudio.Application.Graphs;

/// <summary>
/// Builds a canvas graph from a SPEC 1 rule-set definition (SPEC 2 section 10). Node ids are copied, missing ones are
/// generated (<c>n-</c> and 8 random characters), every position is (0, 0) so the editor lays the graph out, and
/// condition nodes pin the <c>{ id, version }</c> of their inline definition. The format is checked as strictly as
/// the engine reads it (known members only, required and unique sibling orders); the engine validates the rules,
/// condition clauses and gate inputs.
/// </summary>
public static class ExpressionImporter
{
    private const string IdCharacters = "abcdefghijklmnopqrstuvwxyz0123456789";

    private const int MaxExpressionNodes = GraphShapeCheck.MaxNodes - 1;

    private static readonly string[] Kinds = ["rule", "condition", GateOperators.And, GateOperators.Or, GateOperators.Xor, GateOperators.Not];

    private static readonly string[] RuleMembers = ["kind", "id", "order", "rule", "parameters"];

    private static readonly string[] GroupMembers = ["kind", "id", "order", "children"];

    private static readonly string[] ConditionNodeMembers = ["kind", "id", "order", "condition"];

    private static readonly string[] ConditionMembers = ["id", "version", "match", "clauses"];

    private static readonly string TooManyNodes = string.Create(
        CultureInfo.InvariantCulture,
        $"a graph has at most {GraphShapeCheck.MaxNodes} nodes, so an expression can have at most {MaxExpressionNodes}");

    /// <summary>Imports a rule-set definition.</summary>
    /// <param name="definition">
    /// The definition: <c>contextSchema</c>, <c>evaluationMode</c> (default <c>ShortCircuit</c>) and
    /// <c>expression</c> are read; other top-level members are ignored, but must have unique, valid names.
    /// </param>
    /// <returns>
    /// The graph and the inline condition definitions, or up to <see cref="GraphShapeCheck.MaxProblems"/>
    /// <c>definition-invalid</c> problems whose message starts with the JSON location (or with the graph location, for
    /// a problem found by <see cref="GraphShapeCheck"/>).
    /// </returns>
    public static ImportResult Import(JsonElement definition)
    {
        var problems = new List<Problem>();
        if (definition.ValueKind != JsonValueKind.Object)
        {
            return Failed(problems, null, "definition", "must be a JSON object");
        }

        _ = CheckMembers(problems, null, "definition", definition, null);
        var top = Members(definition);
        var contextSchema = ReadText(problems, null, top, "contextSchema", "contextSchema", required: true);

        var mode = EvaluationModes.ShortCircuit;
        if (top.TryGetValue("evaluationMode", out var modeElement))
        {
            if (modeElement.ValueKind != JsonValueKind.String
                || !JsonInput.TryReadString(modeElement, out mode)
                || !EvaluationModes.IsValid(mode))
            {
                Add(problems, null, "evaluationMode", $"must be '{EvaluationModes.ShortCircuit}' or '{EvaluationModes.Full}'");
            }
        }

        if (!top.TryGetValue("expression", out var expression) || expression.ValueKind != JsonValueKind.Object)
        {
            return Failed(problems, null, "expression", "must be a JSON object");
        }

        var walk = new Walk(problems);
        walk.Run(expression);
        if (problems.Count > 0)
        {
            return Failed(problems);
        }

        var graph = walk.ToGraph(contextSchema!, mode);
        var shape = GraphShapeCheck.Check(graph);
        return shape.Count > 0 ? Failed([.. shape]) : new ImportResult(graph, walk.Conditions, []);
    }

    private static ImportResult Failed(List<Problem> problems, string? nodeId, string location, string message)
    {
        Add(problems, nodeId, location, message);
        return Failed(problems);
    }

    private static ImportResult Failed(List<Problem> problems) =>
        new(null, new Dictionary<ConditionRef, ConditionDefinition>(), problems);

    private static void Add(List<Problem> problems, string? nodeId, string location, string message)
    {
        if (problems.Count < GraphShapeCheck.MaxProblems)
        {
            problems.Add(new Problem(ProblemCodes.DefinitionInvalid, ProblemSeverities.Error, JsonInput.NodeIdOrNull(nodeId), $"{location}: {message}"));
        }
    }

    // Reports member names that cannot be read, repeated names, and (when known is given) unknown names.
    // Returns whether there were none: problems past the cap are dropped, so the count cannot tell.
    private static bool CheckMembers(List<Problem> problems, string? nodeId, string location, JsonElement element, string[]? known)
    {
        var valid = true;
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var property in element.EnumerateObject())
        {
            if (!JsonInput.TryReadName(property, out var name))
            {
                Add(problems, nodeId, location, "a member name " + JsonInput.BadText);
                valid = false;
            }
            else if (!names.Add(name))
            {
                Add(problems, nodeId, location, $"has the member '{JsonInput.Echo(name)}' twice");
                valid = false;
            }
            else if (known is not null && !known.Contains(name, StringComparer.Ordinal))
            {
                Add(problems, nodeId, $"{location}.{JsonInput.Echo(name)}", "is not a known field");
                valid = false;
            }
        }

        return valid;
    }

    // The members whose names can be read, the first of each name. Lookups never decode names, so they cannot throw.
    private static Dictionary<string, JsonElement> Members(JsonElement element)
    {
        var members = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var property in element.EnumerateObject())
        {
            if (JsonInput.TryReadName(property, out var name))
            {
                members.TryAdd(name, property.Value);
            }
        }

        return members;
    }

    // Reads a non-empty string member; null (with a problem) when missing or not clean text.
    private static string? ReadText(
        List<Problem> problems, string? nodeId, Dictionary<string, JsonElement> members, string member, string location, bool required)
    {
        if (!members.TryGetValue(member, out var value))
        {
            if (required)
            {
                Add(problems, nodeId, location, "must be a non-empty string");
            }

            return null;
        }

        if (value.ValueKind != JsonValueKind.String)
        {
            Add(problems, nodeId, location, required ? "must be a non-empty string" : "must be a string");
            return null;
        }

        if (!JsonInput.TryReadString(value, out var text))
        {
            Add(problems, nodeId, location, JsonInput.BadText);
            return null;
        }

        if (required && string.IsNullOrWhiteSpace(text))
        {
            Add(problems, nodeId, location, "must be a non-empty string");
            return null;
        }

        return text;
    }

    /// <summary>An expression node read so far: its graph node without an id yet, and the edge to its parent.</summary>
    private sealed record Entry(string? Id, GraphNode Node, int Parent, int? Order);

    private sealed record Pending(JsonElement Element, string Location, int Parent, int? Order);

    private sealed class Walk(List<Problem> problems)
    {
        private readonly List<Entry> _entries = [];

        private readonly Dictionary<ConditionRef, string> _conditionTexts = [];

        // Nodes read or waiting to be read; never more than an expression may have.
        private int _seen = 1;

        public Dictionary<ConditionRef, ConditionDefinition> Conditions { get; } = [];

        public void Run(JsonElement root)
        {
            var pending = new Stack<Pending>([new Pending(root, "expression", -1, null)]);
            while (problems.Count < GraphShapeCheck.MaxProblems && pending.TryPop(out var item))
            {
                var children = Read(item);
                var parent = _entries.Count - 1;

                // Children are pushed last first, so the node list is in run order.
                for (var i = children.Count - 1; i >= 0; i--)
                {
                    pending.Push(children[i] with { Parent = parent });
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
        private List<Pending> Read(Pending item)
        {
            var (element, location) = (item.Element, item.Location);
            if (element.ValueKind != JsonValueKind.Object)
            {
                Add(problems, null, location, "must be a JSON object");
                return [];
            }

            var members = Members(element);
            var id = ReadText(problems, null, members, "id", location + ".id", required: false);
            var kind = members.TryGetValue("kind", out var kindElement)
                && kindElement.ValueKind == JsonValueKind.String
                && JsonInput.TryReadString(kindElement, out var kindText)
                    ? kindText
                    : null;
            GraphNode? node;
            List<Pending> children = [];
            switch (kind)
            {
                case "rule":
                    _ = CheckMembers(problems, id, location, element, RuleMembers);
                    node = ReadRule(members, location, id);
                    break;
                case "condition":
                    _ = CheckMembers(problems, id, location, element, ConditionNodeMembers);
                    node = ReadCondition(members, location, id);
                    break;
                case GateOperators.And or GateOperators.Or or GateOperators.Xor or GateOperators.Not:
                    _ = CheckMembers(problems, id, location, element, GroupMembers);
                    node = new GraphNode(string.Empty, GraphNodeTypes.Gate, Origin, kind, null, null, null);
                    children = ReadChildren(members, location, id);
                    break;
                default:
                    Add(problems, id, location + ".kind", $"must be one of {string.Join(", ", Kinds)}");
                    return [];
            }

            if (node is null)
            {
                return [];
            }

            _entries.Add(new Entry(id, node, item.Parent, item.Order));
            return children;
        }

        private GraphNode? ReadRule(Dictionary<string, JsonElement> members, string location, string? id)
        {
            var rule = ReadText(problems, id, members, "rule", location + ".rule", required: true);
            JsonElement? parameters = null;
            if (members.TryGetValue("parameters", out var value) && value.ValueKind != JsonValueKind.Null)
            {
                if (value.ValueKind != JsonValueKind.Object)
                {
                    Add(problems, id, location + ".parameters", "must be a JSON object");
                    return null;
                }

                if (JsonInput.ContentProblem(value) is { } problem)
                {
                    Add(problems, id, location + ".parameters", problem);
                    return null;
                }

                parameters = value.Clone();
            }

            return rule is null ? null : new GraphNode(string.Empty, GraphNodeTypes.CodeRule, Origin, null, null, rule, parameters);
        }

        private GraphNode? ReadCondition(Dictionary<string, JsonElement> members, string location, string? id)
        {
            location += ".condition";
            if (!members.TryGetValue("condition", out var condition) || condition.ValueKind != JsonValueKind.Object)
            {
                Add(problems, id, location, "must be a JSON object");
                return null;
            }

            // Validity is tracked here, not by counting problems: past the cap they are dropped.
            var valid = CheckMembers(problems, id, location, condition, ConditionMembers);
            var fields = Members(condition);
            var conditionId = ReadText(problems, id, fields, "id", location + ".id", required: true);
            if (!fields.TryGetValue("version", out var versionElement)
                || versionElement.ValueKind != JsonValueKind.Number
                || !versionElement.TryGetInt32(out var version))
            {
                Add(problems, id, location + ".version", "must be a whole number");
                valid = false;
                version = 0;
            }

            string? match = null;
            if (fields.ContainsKey("match"))
            {
                match = ReadText(problems, id, fields, "match", location + ".match", required: false);
            }
            else
            {
                Add(problems, id, location + ".match", "must be a string");
            }

            if (!fields.TryGetValue("clauses", out var clauses) || clauses.ValueKind != JsonValueKind.Array)
            {
                Add(problems, id, location + ".clauses", "must be an array");
                valid = false;
            }
            else if (JsonInput.ContentProblem(clauses) is { } problem)
            {
                Add(problems, id, location + ".clauses", problem);
                valid = false;
            }

            if (!valid || conditionId is null || match is null)
            {
                return null;
            }

            var reference = new ConditionRef(conditionId, version);
            var text = Canonical(match, clauses);
            if (_conditionTexts.TryGetValue(reference, out var known))
            {
                if (known != text)
                {
                    Add(problems, id, location, string.Create(
                        CultureInfo.InvariantCulture,
                        $"'{JsonInput.Echo(reference.Id)}' version {reference.Version} is defined twice, with different content"));
                    return null;
                }
            }
            else
            {
                _conditionTexts.Add(reference, text);
                Conditions.Add(reference, new ConditionDefinition(match, clauses.Clone()));
            }

            return new GraphNode(string.Empty, GraphNodeTypes.Condition, Origin, null, reference, null, null);
        }

        private List<Pending> ReadChildren(Dictionary<string, JsonElement> members, string location, string? id)
        {
            if (!members.TryGetValue("children", out var children) || children.ValueKind != JsonValueKind.Array)
            {
                Add(problems, id, location + ".children", "must be an array");
                return [];
            }

            var length = children.GetArrayLength();
            if (_seen + length > MaxExpressionNodes)
            {
                Add(problems, null, "expression", TooManyNodes);
                return [];
            }

            _seen += length;
            var read = new List<(Pending Child, int Key)>(length);
            var orders = new HashSet<int>();
            var index = 0;
            foreach (var child in children.EnumerateArray())
            {
                var childLocation = string.Create(CultureInfo.InvariantCulture, $"{location}.children[{index++}]");
                var key = int.MaxValue;
                if (child.ValueKind == JsonValueKind.Object)
                {
                    key = ReadOrder(child, childLocation, orders);
                }

                read.Add((new Pending(child, childLocation, -1, null), key));
            }

            // OrderBy is stable. Children with an order problem are reported, so the result is not used.
            return read
                .OrderBy(c => c.Key)
                .Select((c, i) => c.Child with { Order = (i + 1) * 10 })
                .ToList();
        }

        private int ReadOrder(JsonElement child, string location, HashSet<int> orders)
        {
            var members = Members(child);
            var childId = members.TryGetValue("id", out var idElement)
                && idElement.ValueKind == JsonValueKind.String
                && JsonInput.TryReadString(idElement, out var text)
                    ? text
                    : null;
            if (!members.TryGetValue("order", out var order))
            {
                Add(problems, childId, location + ".order", "is required");
                return int.MaxValue;
            }

            if (order.ValueKind != JsonValueKind.Number || !order.TryGetInt32(out var key))
            {
                Add(problems, childId, location + ".order", "must be a whole number");
                return int.MaxValue;
            }

            if (!orders.Add(key))
            {
                Add(problems, childId, location + ".order", string.Create(
                    CultureInfo.InvariantCulture, $"{key} is used by another child"));
            }

            return key;
        }

        // The definition as one text that ignores member order, to compare two inline copies of a condition version.
        private static string Canonical(string match, JsonElement clauses) => match + "\n" + JsonInput.Canonical(clauses);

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
