using System.Text.Json;
using RuleStudio.Application.Graphs;
using RuleStudio.Domain;

namespace RuleStudio.Application.Tests.Graphs;

internal static class TestGraphs
{
    // The example of SPEC 2, section 10.
    public const string SpecExample = """
        {
          "schemaVersion": 1,
          "contextSchema": "loan-application",
          "evaluationMode": "ShortCircuit",
          "nodes": [
            { "id": "decision", "type": "decision", "position": { "x": 980, "y": 200 } },
            { "id": "n-and", "type": "gate", "operator": "and", "position": { "x": 780, "y": 200 } },
            { "id": "n-adult", "type": "condition", "condition": { "id": "applicant.is-adult", "version": 2 }, "position": { "x": 60, "y": 40 } },
            { "id": "n-or", "type": "gate", "operator": "or", "position": { "x": 540, "y": 200 } },
            { "id": "n-country", "type": "codeRule", "rule": "applicant.country-in", "parameters": { "countries": ["BE", "LU", "NL"] }, "position": { "x": 60, "y": 160 } },
            { "id": "n-guarantor", "type": "codeRule", "rule": "loan.has-guarantor", "position": { "x": 60, "y": 260 } },
            { "id": "n-not", "type": "gate", "operator": "not", "position": { "x": 540, "y": 360 } },
            { "id": "n-blacklisted", "type": "codeRule", "rule": "applicant.is-blacklisted", "position": { "x": 60, "y": 360 } }
          ],
          "edges": [
            { "id": "e1", "source": "n-and", "target": "decision" },
            { "id": "e2", "source": "n-adult", "target": "n-and", "order": 10 },
            { "id": "e3", "source": "n-or", "target": "n-and", "order": 20 },
            { "id": "e4", "source": "n-not", "target": "n-and", "order": 30 },
            { "id": "e5", "source": "n-country", "target": "n-or", "order": 10 },
            { "id": "e6", "source": "n-guarantor", "target": "n-or", "order": 20 },
            { "id": "e7", "source": "n-blacklisted", "target": "n-not", "order": 10 }
          ]
        }
        """;

    // The expression of SPEC 1 section 5.1 with node ids, and the condition of SPEC 2 section 5.4 as its first child.
    public const string SpecExpression = """
        {
          "id": "n-and", "kind": "and",
          "children": [
            {
              "id": "n-adult", "kind": "condition", "order": 10,
              "condition": {
                "id": "applicant.is-adult", "version": 2, "match": "all",
                "clauses": [ { "field": "applicant.age", "operator": "gte", "value": 18 } ]
              }
            },
            {
              "id": "n-or", "kind": "or", "order": 20,
              "children": [
                {
                  "id": "n-country", "kind": "rule", "order": 10, "rule": "applicant.country-in",
                  "parameters": { "countries": ["BE", "LU", "NL"] }
                },
                { "id": "n-guarantor", "kind": "rule", "order": 20, "rule": "loan.has-guarantor" }
              ]
            },
            {
              "id": "n-not", "kind": "not", "order": 30,
              "children": [
                { "id": "n-blacklisted", "kind": "rule", "order": 10, "rule": "applicant.is-blacklisted" }
              ]
            }
          ]
        }
        """;

    public static readonly ConditionRef AdultRef = new("applicant.is-adult", 2);

    public static readonly ConditionDefinition AdultDefinition = new(
        "all",
        JsonElement.Parse("""[ { "field": "applicant.age", "operator": "gte", "value": 18 } ]"""));

    public static CanvasGraph Spec() => Parse(SpecExample);

    public static CanvasGraph Parse(string json) => JsonSerializer.Deserialize<CanvasGraph>(json, JsonSerializerOptions.Web)!;

    public static GraphNode Decision() => new(CanvasGraph.DecisionNodeId, GraphNodeTypes.Decision, Origin, null, null, null, null);

    public static GraphNode Gate(string id, string op) => new(id, GraphNodeTypes.Gate, Origin, op, null, null, null);

    public static GraphNode Condition(string id, string condition = "applicant.is-adult", int version = 2) =>
        new(id, GraphNodeTypes.Condition, Origin, null, new ConditionRef(condition, version), null, null);

    public static GraphNode Rule(string id, string rule = "loan.has-guarantor") =>
        new(id, GraphNodeTypes.CodeRule, Origin, null, null, rule, null);

    public static GraphEdge Edge(string source, string target, int? order = null) =>
        new($"e-{source}-{target}", source, target, order);

    public static CanvasGraph Graph(IReadOnlyList<GraphNode> nodes, IReadOnlyList<GraphEdge> edges) =>
        new(CanvasGraph.CurrentSchemaVersion, "loan-application", EvaluationModes.ShortCircuit, nodes, edges);

    public static ConditionDefinition? Adult(ConditionRef reference) => reference == AdultRef ? AdultDefinition : null;

    private static readonly GraphPosition Origin = new(0, 0);
}
