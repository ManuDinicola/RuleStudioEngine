using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using RuleStudio.Application.Graphs;
using RuleStudio.Domain;
using static RuleStudio.Application.Tests.Graphs.TestGraphs;

namespace RuleStudio.Application.Tests.Graphs;

public sealed partial class ExpressionImporterTests
{
    [Fact]
    public void A_definition_becomes_a_graph_with_its_conditions()
    {
        var result = ExpressionImporter.Import(Definition(SpecExpression, "Full"));

        Assert.Empty(result.Problems);
        var graph = result.Graph!;
        Assert.Equal((1, "loan-application", "Full"), (graph.SchemaVersion, graph.ContextSchema, graph.EvaluationMode));
        Assert.Equal(
            ["decision", "n-and", "n-adult", "n-or", "n-country", "n-guarantor", "n-not", "n-blacklisted"],
            graph.Nodes.Select(n => n.Id));
        Assert.All(graph.Nodes, n => Assert.Equal(new GraphPosition(0, 0), n.Position));
        Assert.Equal(new ConditionRef("applicant.is-adult", 2), graph.Nodes[2].Condition);
        Assert.Equal(("and", "not"), (graph.Nodes[1].Operator, graph.Nodes[6].Operator));
        Assert.Equal("applicant.country-in", graph.Nodes[4].Rule);
        Assert.Equal(3, graph.Nodes[4].Parameters!.Value.GetProperty("countries").GetArrayLength());
        Assert.Null(graph.Nodes[5].Parameters);
        Assert.Equal(
            [("n-and", "decision", (int?)null), ("n-adult", "n-and", 10), ("n-or", "n-and", 20), ("n-country", "n-or", 10),
             ("n-guarantor", "n-or", 20), ("n-not", "n-and", 30), ("n-blacklisted", "n-not", 10)],
            graph.Edges.Select(e => (e.Source, e.Target, e.Order)));
        Assert.Equal(graph.Edges.Count, graph.Edges.Select(e => e.Id).Distinct().Count());
        Assert.Empty(GraphShapeCheck.Check(graph));
        Assert.Empty(StructuralValidator.Validate(graph));

        var (reference, definition) = Assert.Single(result.Conditions);
        Assert.Equal(AdultRef, reference);
        Assert.Equal("all", definition.Match);
        Assert.True(JsonElement.DeepEquals(AdultDefinition.Clauses, definition.Clauses));
    }

    [Fact]
    public void Import_then_build_gives_the_same_expression()
    {
        var result = ExpressionImporter.Import(Definition(SpecExpression));

        var built = ExpressionBuilder.Build(result.Graph!, r => result.Conditions.GetValueOrDefault(r));

        Assert.Empty(built.Problems);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(SpecExpression), built.Expression), built.Expression?.ToJsonString());
    }

    [Fact]
    public void Missing_ids_are_generated()
    {
        var expression = StripIds(JsonNode.Parse(SpecExpression)!);
        var result = ExpressionImporter.Import(Definition(expression.ToJsonString()));

        var generated = result.Graph!.Nodes.Skip(1).Select(n => n.Id).ToList();
        Assert.All(generated, id => Assert.Matches(GeneratedId(), id));
        Assert.Equal(7, generated.Distinct().Count());

        var built = ExpressionBuilder.Build(result.Graph, r => result.Conditions.GetValueOrDefault(r)).Expression!;
        Assert.True(JsonNode.DeepEquals(expression, StripIds(built)), built.ToJsonString());
    }

    [Fact]
    public void Orders_are_rewritten_in_run_order()
    {
        var result = ExpressionImporter.Import(Definition("""
            { "kind": "or", "children": [
              { "kind": "rule", "id": "c", "order": 40, "rule": "rule.c" },
              { "kind": "rule", "id": "a", "order": 75, "rule": "rule.a" },
              { "kind": "rule", "id": "b", "order": 2, "rule": "rule.b" } ] }
            """));

        Assert.Equal([("b", 10), ("c", 20), ("a", 30)], result.Graph!.Edges.Skip(1).Select(e => (e.Source, e.Order!.Value)));
    }

    [Fact]
    public void The_evaluation_mode_defaults_to_short_circuit()
    {
        var definition = JsonElement.Parse("""
            { "contextSchema": "loan-application", "expression": { "kind": "rule", "rule": "loan.has-guarantor" } }
            """);

        Assert.Equal(EvaluationModes.ShortCircuit, ExpressionImporter.Import(definition).Graph!.EvaluationMode);
    }

    [Fact]
    public void The_same_condition_version_is_returned_once()
    {
        var result = ExpressionImporter.Import(Definition($$"""
            { "kind": "and", "children": [ {{Adult(10)}}, {{Adult(20)}} ] }
            """));

        Assert.Empty(result.Problems);
        Assert.Single(result.Conditions);
    }

    [Fact]
    public void Two_definitions_of_one_condition_version_are_a_problem()
    {
        var other = Adult(20).Replace("18", "21", StringComparison.Ordinal);
        var result = ExpressionImporter.Import(Definition($$"""
            { "kind": "and", "children": [ {{Adult(10)}}, {{other}} ] }
            """));

        Assert.Null(result.Graph);
        Assert.Equal(
            "expression.children[1].condition: 'applicant.is-adult' version 2 is defined twice, with different content",
            Assert.Single(result.Problems).Message);
    }

    [Theory]
    [InlineData("""[]""", "definition: must be a JSON object")]
    [InlineData("""{ "expression": { "kind": "rule", "rule": "r" } }""", "contextSchema: must be a non-empty string")]
    [InlineData("""{ "contextSchema": 3, "expression": { "kind": "rule", "rule": "r" } }""", "contextSchema: must be a non-empty string")]
    [InlineData("""{ "contextSchema": "s", "evaluationMode": "full", "expression": { "kind": "rule", "rule": "r" } }""", "evaluationMode: must be 'ShortCircuit' or 'Full'")]
    [InlineData("""{ "contextSchema": "s" }""", "expression: must be a JSON object")]
    [InlineData("""{ "contextSchema": "s", "expression": [] }""", "expression: must be a JSON object")]
    [InlineData("""{ "contextSchema": "s", "expression": { "rule": "r" } }""", "expression.kind: must be one of rule, condition, and, or, xor, not")]
    [InlineData("""{ "contextSchema": "s", "expression": { "kind": "nand", "children": [] } }""", "expression.kind: must be one of rule, condition, and, or, xor, not")]
    [InlineData("""{ "contextSchema": "s", "expression": { "kind": "rule", "id": 5, "rule": "r" } }""", "expression.id: must be a string")]
    [InlineData("""{ "contextSchema": "s", "expression": { "kind": "rule" } }""", "expression.rule: must be a non-empty string")]
    [InlineData("""{ "contextSchema": "s", "expression": { "kind": "rule", "rule": "r", "parameters": [] } }""", "expression.parameters: must be a JSON object")]
    [InlineData("""{ "contextSchema": "s", "expression": { "kind": "and" } }""", "expression.children: must be an array")]
    [InlineData("""{ "contextSchema": "s", "expression": { "kind": "and", "children": [ 1 ] } }""", "expression.children[0]: must be a JSON object")]
    [InlineData("""{ "contextSchema": "s", "expression": { "kind": "and", "children": [ { "kind": "rule", "rule": "r", "order": 1.5 } ] } }""", "expression.children[0].order: must be a whole number")]
    [InlineData("""{ "contextSchema": "s", "expression": { "kind": "condition" } }""", "expression.condition: must be a JSON object")]
    [InlineData("""{ "contextSchema": "s", "expression": { "kind": "condition", "condition": { "version": 1, "match": "all", "clauses": [] } } }""", "expression.condition.id: must be a non-empty string")]
    [InlineData("""{ "contextSchema": "s", "expression": { "kind": "condition", "condition": { "id": "c", "version": "1", "match": "all", "clauses": [] } } }""", "expression.condition.version: must be a whole number")]
    [InlineData("""{ "contextSchema": "s", "expression": { "kind": "condition", "condition": { "id": "c", "version": 1, "clauses": [] } } }""", "expression.condition.match: must be a string")]
    [InlineData("""{ "contextSchema": "s", "expression": { "kind": "condition", "condition": { "id": "c", "version": 1, "match": "all" } } }""", "expression.condition.clauses: must be an array")]
    // The graph shape check runs on the result.
    [InlineData("""{ "contextSchema": "s", "expression": { "kind": "condition", "condition": { "id": "C", "version": 1, "match": "all", "clauses": [] } } }""", "nodes[1].condition.id: 'C' is not a valid condition id")]
    [InlineData("""{ "contextSchema": "s", "expression": { "kind": "and", "id": "x", "children": [ { "kind": "rule", "id": "x", "order": 10, "rule": "r" } ] } }""", "nodes[2].id: 'x' is used by another node")]
    [InlineData("""{ "contextSchema": "s", "expression": { "kind": "rule", "id": "decision", "rule": "r" } }""", "nodes[1].id: 'decision' is used by another node")]
    public void Malformed_definitions_are_reported(string json, string message)
    {
        var result = ExpressionImporter.Import(JsonElement.Parse(json));

        Assert.Null(result.Graph);
        Assert.Empty(result.Conditions);
        var problem = Assert.Single(result.Problems, p => p.Message == message);
        Assert.Equal((ProblemCodes.DefinitionInvalid, ProblemSeverities.Error), (problem.Code, problem.Severity));
    }

    [Fact]
    public void Problems_carry_the_node_id_when_there_is_one()
    {
        var result = ExpressionImporter.Import(Definition("""{ "kind": "rule", "id": "n-r" }"""));

        Assert.Equal("n-r", Assert.Single(result.Problems).NodeId);
    }

    [Fact]
    public void Gates_with_the_wrong_number_of_children_are_imported_for_the_validator()
    {
        var result = ExpressionImporter.Import(Definition("""{ "kind": "and", "id": "g", "children": [] }"""));

        Assert.Empty(result.Problems);
        Assert.Equal(ProblemCodes.GateMinInputs, Assert.Single(StructuralValidator.Validate(result.Graph!)).Code);
    }

    [Fact]
    public void A_deep_expression_is_imported_without_recursion_limits()
    {
        var json = new StringBuilder();
        for (var i = 0; i < 998; i++)
        {
            json.Append("""{ "kind": "not", "order": 10, "children": [ """);
        }

        json.Append("""{ "kind": "rule", "order": 10, "rule": "r" }""");
        json.Insert(json.Length, " ] }", 998);

        var result = ExpressionImporter.Import(Definition(json.ToString(), maxDepth: 4000));

        Assert.Empty(result.Problems);
        Assert.Equal(1000, result.Graph!.Nodes.Count);
    }

    [Fact]
    public void An_expression_of_more_than_999_nodes_is_rejected()
    {
        var children = string.Join(", ", Enumerable.Range(1, 999).Select(i => $$"""{ "kind": "rule", "order": {{i}}, "rule": "r" }"""));

        var result = ExpressionImporter.Import(Definition($$"""{ "kind": "and", "children": [ {{children}} ] }"""));

        Assert.Null(result.Graph);
        Assert.Equal("expression: a graph has at most 1000 nodes, so an expression can have at most 999", Assert.Single(result.Problems).Message);
    }

    private static string Adult(int order) => $$"""
        { "kind": "condition", "order": {{order}},
          "condition": { "id": "applicant.is-adult", "version": 2, "match": "all",
            "clauses": [ { "field": "applicant.age", "operator": "gte", "value": 18 } ] } }
        """;

    private static JsonElement Definition(string expression, string mode = "ShortCircuit", int maxDepth = 64)
    {
        var json = $$"""
            { "id": "loan-eligibility", "version": 3, "contextSchema": "loan-application", "evaluationMode": "{{mode}}",
              "expression": {{expression}} }
            """;
        using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = maxDepth });
        return document.RootElement.Clone();
    }

    // Removes every "id" except the one of a condition reference.
    private static JsonNode StripIds(JsonNode expression)
    {
        var copy = expression.DeepClone();
        var stack = new Stack<JsonObject>([copy.AsObject()]);
        while (stack.TryPop(out var node))
        {
            node.Remove("id");
            foreach (var child in node["children"]?.AsArray() ?? [])
            {
                stack.Push(child!.AsObject());
            }
        }

        return copy;
    }

    [GeneratedRegex("^n-[a-z0-9]{8}$")]
    private static partial Regex GeneratedId();
}
