using System.Text.Json;
using System.Text.Json.Nodes;

namespace RuleStudio.Domain.Tests;

public sealed class CanvasGraphTests
{
    // The example of SPEC 2, section 10.
    private const string SpecExample = """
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

    private static readonly JsonSerializerOptions Web = JsonSerializerOptions.Web;

    [Fact]
    public void The_spec_example_deserializes_into_the_model()
    {
        var graph = JsonSerializer.Deserialize<CanvasGraph>(SpecExample, Web)!;

        Assert.Equal(1, graph.SchemaVersion);
        Assert.Equal("loan-application", graph.ContextSchema);
        Assert.Equal("ShortCircuit", graph.EvaluationMode);
        Assert.Equal(8, graph.Nodes.Count);
        Assert.Equal(7, graph.Edges.Count);
        Assert.Equal(new GraphEdge("e1", "n-and", "decision", null), graph.Edges[0]);
        Assert.Equal(new GraphEdge("e2", "n-adult", "n-and", 10), graph.Edges[1]);

        var gate = graph.Nodes[1];
        Assert.Equal(("n-and", GraphNodeTypes.Gate, "and"), (gate.Id, gate.Type, gate.Operator));
        Assert.Equal(new GraphPosition(780, 200), gate.Position);

        var condition = graph.Nodes[2];
        Assert.Equal(GraphNodeTypes.Condition, condition.Type);
        Assert.Equal(new ConditionRef("applicant.is-adult", 2), condition.Condition);

        var codeRule = graph.Nodes[4];
        Assert.Equal(GraphNodeTypes.CodeRule, codeRule.Type);
        Assert.Equal("applicant.country-in", codeRule.Rule);
        Assert.Equal(3, codeRule.Parameters!.Value.GetProperty("countries").GetArrayLength());
    }

    [Fact]
    public void The_spec_example_round_trips_in_camel_case_without_null_members()
    {
        var graph = JsonSerializer.Deserialize<CanvasGraph>(SpecExample, Web)!;

        var json = JsonSerializer.Serialize(graph, Web);

        // Deep equality fails on a renamed member and on an added "member": null alike.
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(SpecExample), JsonNode.Parse(json)), json);
    }

    [Fact]
    public void An_empty_graph_has_only_the_decision()
    {
        var graph = CanvasGraph.Empty("loan-application");

        var json = JsonSerializer.Serialize(graph, Web);

        const string Expected = """
            {
              "schemaVersion": 1,
              "contextSchema": "loan-application",
              "evaluationMode": "ShortCircuit",
              "nodes": [ { "id": "decision", "type": "decision", "position": { "x": 0, "y": 0 } } ],
              "edges": []
            }
            """;
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(Expected), JsonNode.Parse(json)), json);
    }
}
