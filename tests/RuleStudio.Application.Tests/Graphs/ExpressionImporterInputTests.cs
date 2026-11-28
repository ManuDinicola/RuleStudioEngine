using System.Diagnostics;
using System.Text.Json;
using RuleStudio.Application.Graphs;

namespace RuleStudio.Application.Tests.Graphs;

// Hostile definitions: bad text, duplicate members, deep content, huge arrays. Never an exception.
public sealed class ExpressionImporterInputTests
{
    private const string Lone = @"\ud800";

    [Theory]
    [InlineData($$"""{ "contextSchema": "{{Lone}}", "expression": { "kind": "rule", "rule": "r" } }""", "contextSchema: contains an unpaired surrogate or U+0000")]
    [InlineData("""{ "contextSchema": "a\u0000b", "expression": { "kind": "rule", "rule": "r" } }""", "contextSchema: contains an unpaired surrogate or U+0000")]
    [InlineData($$"""{ "contextSchema": "s", "evaluationMode": "{{Lone}}", "expression": { "kind": "rule", "rule": "r" } }""", "evaluationMode: must be 'ShortCircuit' or 'Full'")]
    [InlineData($$"""{ "{{Lone}}": 1, "contextSchema": "s", "expression": { "kind": "rule", "rule": "r" } }""", "definition: a member name contains an unpaired surrogate or U+0000")]
    [InlineData($$"""{ "contextSchema": "s", "expression": { "kind": "{{Lone}}" } }""", "expression.kind: must be one of rule, condition, and, or, xor, not")]
    [InlineData($$"""{ "contextSchema": "s", "expression": { "kind": "rule", "rule": "r", "id": "{{Lone}}" } }""", "expression.id: contains an unpaired surrogate or U+0000")]
    [InlineData($$"""{ "contextSchema": "s", "expression": { "kind": "rule", "rule": "{{Lone}}" } }""", "expression.rule: contains an unpaired surrogate or U+0000")]
    [InlineData($$"""{ "contextSchema": "s", "expression": { "kind": "rule", "rule": "r", "{{Lone}}": 1 } }""", "expression: a member name contains an unpaired surrogate or U+0000")]
    [InlineData($$"""{ "contextSchema": "s", "expression": { "kind": "rule", "rule": "r", "parameters": { "a": "{{Lone}}" } } }""", "expression.parameters: contains an unpaired surrogate or U+0000")]
    [InlineData("""{ "contextSchema": "s", "expression": { "kind": "rule", "rule": "r", "parameters": { "a\u0000": 1 } } }""", "expression.parameters: contains an unpaired surrogate or U+0000")]
    [InlineData($$"""{ "contextSchema": "s", "expression": { "kind": "condition", "condition": { "id": "{{Lone}}", "version": 1, "match": "all", "clauses": [] } } }""", "expression.condition.id: contains an unpaired surrogate or U+0000")]
    [InlineData($$"""{ "contextSchema": "s", "expression": { "kind": "condition", "condition": { "id": "c", "version": 1, "match": "{{Lone}}", "clauses": [] } } }""", "expression.condition.match: contains an unpaired surrogate or U+0000")]
    [InlineData($$"""{ "contextSchema": "s", "expression": { "kind": "condition", "condition": { "id": "c", "version": 1, "match": "all", "clauses": [ "{{Lone}}" ] } } }""", "expression.condition.clauses: contains an unpaired surrogate or U+0000")]
    [InlineData("""{ "contextSchema": "s", "expression": { "kind": "condition", "condition": { "id": "c", "version": 1, "match": "all", "clauses": [ { "v": "\u0000" } ] } } }""", "expression.condition.clauses: contains an unpaired surrogate or U+0000")]
    // Duplicate members.
    [InlineData("""{ "contextSchema": "s", "contextSchema": "t", "expression": { "kind": "rule", "rule": "r" } }""", "definition: has the member 'contextSchema' twice")]
    [InlineData("""{ "contextSchema": "s", "expression": { "kind": "rule", "rule": "r", "rule": "q" } }""", "expression: has the member 'rule' twice")]
    [InlineData("""{ "contextSchema": "s", "expression": { "kind": "rule", "rule": "r", "parameters": { "a": 1, "a": 2 } } }""", "expression.parameters: has the member 'a' twice")]
    [InlineData("""{ "contextSchema": "s", "expression": { "kind": "condition", "condition": { "id": "c", "id": "c", "version": 1, "match": "all", "clauses": [] } } }""", "expression.condition: has the member 'id' twice")]
    [InlineData("""{ "contextSchema": "s", "expression": { "kind": "condition", "condition": { "id": "c", "version": 1, "match": "all", "clauses": [ { "a": 1, "a": 1 } ] } } }""", "expression.condition.clauses: has the member 'a' twice")]
    // Unknown members, as the engine reads them.
    [InlineData("""{ "contextSchema": "s", "expression": { "kind": "rule", "rule": "r", "paramaters": { "x": 1 } } }""", "expression.paramaters: is not a known field")]
    [InlineData("""{ "contextSchema": "s", "expression": { "kind": "and", "children": [], "rule": "r" } }""", "expression.rule: is not a known field")]
    [InlineData("""{ "contextSchema": "s", "expression": { "kind": "condition", "condition": { "id": "c", "version": 1, "match": "all", "clauses": [], "name": "x" } } }""", "expression.condition.name: is not a known field")]
    // Sibling orders.
    [InlineData("""{ "contextSchema": "s", "expression": { "kind": "and", "children": [ { "kind": "rule", "rule": "r", "order": 10 }, { "kind": "rule", "rule": "q" } ] } }""", "expression.children[1].order: is required")]
    [InlineData("""{ "contextSchema": "s", "expression": { "kind": "and", "children": [ { "kind": "rule", "rule": "r", "order": 10 }, { "kind": "rule", "rule": "q", "order": 10 } ] } }""", "expression.children[1].order: 10 is used by another child")]
    public void Bad_input_is_reported_not_thrown(string json, string message)
    {
        var result = ExpressionImporter.Import(Parse(json));

        Assert.Null(result.Graph);
        var problem = Assert.Single(result.Problems, p => p.Message == message);
        Assert.Equal(ProblemCodes.DefinitionInvalid, problem.Code);
    }

    [Fact]
    public void Problems_of_a_node_carry_its_id()
    {
        var result = ExpressionImporter.Import(Parse("""
            { "contextSchema": "s", "expression": { "kind": "rule", "id": "n-r", "rule": "r", "parameters": { "a": 1, "a": 2 } } }
            """));

        Assert.Equal("n-r", Assert.Single(result.Problems).NodeId);
    }

    [Fact]
    public void Null_parameters_are_absent()
    {
        var result = ExpressionImporter.Import(Parse("""
            { "contextSchema": "s", "expression": { "kind": "rule", "rule": "r", "parameters": null } }
            """));

        Assert.Empty(result.Problems);
        Assert.Null(result.Graph!.Nodes[1].Parameters);
    }

    [Theory]
    [InlineData(32, true)]
    [InlineData(33, false)]
    public void Parameters_and_clauses_nest_at_most_32_levels(int depth, bool accepted)
    {
        var value = Nested(depth);
        var json = $$"""
            { "contextSchema": "s", "expression": { "kind": "and", "children": [
              { "kind": "rule", "order": 10, "rule": "r", "parameters": {{value}} },
              { "kind": "condition", "order": 20, "condition": { "id": "c", "version": 1, "match": "all", "clauses": [ {{Nested(depth - 1)}} ] } } ] } }
            """;

        var result = ExpressionImporter.Import(Parse(json));

        if (accepted)
        {
            Assert.Empty(result.Problems);
        }
        else
        {
            Assert.Equal(
                ["expression.children[0].parameters: must not be nested more than 32 levels",
                 "expression.children[1].condition.clauses: must not be nested more than 32 levels"],
                result.Problems.Select(p => p.Message));
        }
    }

    [Fact]
    public void A_gate_with_a_million_children_is_rejected_before_reading_them()
    {
        var children = string.Join(",", Enumerable.Repeat("1", 1_000_000));
        var definition = Parse($$"""{ "contextSchema": "s", "expression": { "kind": "and", "children": [ {{children}} ] } }""");
        var watch = Stopwatch.StartNew();

        var result = ExpressionImporter.Import(definition);

        Assert.Equal(
            "expression: a graph has at most 1000 nodes, so an expression can have at most 999",
            Assert.Single(result.Problems).Message);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(5), watch.Elapsed.ToString());
    }

    [Fact]
    public void At_most_100_problems_are_reported()
    {
        var children = string.Join(",", Enumerable.Range(1, 900).Select(i => $$"""{ "kind": "nope", "order": {{i}} }"""));

        var result = ExpressionImporter.Import(Parse($$"""{ "contextSchema": "s", "expression": { "kind": "and", "children": [ {{children}} ] } }"""));

        Assert.Equal(GraphShapeCheck.MaxProblems, result.Problems.Count);
    }

    [Theory]
    [InlineData("""{ "id": "c", "version": 1, "match": "all" }""")]
    [InlineData("""{ "id": "c", "version": 1, "match": "all", "clauses": {} }""")]
    [InlineData("""{ "id": "c", "version": 1, "match": "all", "clauses": [ { "a": 1, "a": 2 } ] }""")]
    [InlineData("""{ "id": "c", "version": 1, "match": "all", "clauses": [], "clauses": [] }""")]
    public void A_bad_condition_after_the_problem_cap_is_still_rejected(string condition)
    {
        // 99 bad children, then a condition whose unknown member is the 100th problem, so its own problems are dropped.
        var bad = Enumerable.Range(1, 99).Select(i => $$"""{ "kind": "nope", "order": {{i}} }""");
        var last = $$"""{ "kind": "condition", "order": 100, "extra": 1, "condition": {{condition}} }""";
        var json = $$"""{ "contextSchema": "s", "expression": { "kind": "and", "children": [ {{string.Join(", ", bad)}}, {{last}} ] } }""";

        var result = ExpressionImporter.Import(Parse(json));

        Assert.Null(result.Graph);
        Assert.Empty(result.Conditions);
        Assert.Equal(GraphShapeCheck.MaxProblems, result.Problems.Count);
        Assert.Equal("expression.children[99].extra: is not a known field", result.Problems[^1].Message);
    }

    [Fact]
    public void Echoed_values_are_truncated()
    {
        var name = new string('x', 10_000);

        var result = ExpressionImporter.Import(Parse($$"""
            { "contextSchema": "s", "expression": { "kind": "rule", "rule": "r", "{{name}}": 1 } }
            """));

        Assert.Equal($"expression.{new string('x', 64)}…: is not a known field", Assert.Single(result.Problems).Message);
    }

    [Fact]
    public void Huge_numbers_in_clauses_are_compared_as_text()
    {
        static string Condition(int order, string value) => $$"""
            { "kind": "condition", "order": {{order}}, "condition": { "id": "c", "version": 1, "match": "all", "clauses": [ {{value}} ] } }
            """;
        var same = $$"""{ "contextSchema": "s", "expression": { "kind": "and", "children": [ {{Condition(10, "1e999999999")}}, {{Condition(20, "1e999999999")}} ] } }""";
        var different = $$"""{ "contextSchema": "s", "expression": { "kind": "and", "children": [ {{Condition(10, "1e2147483647")}}, {{Condition(20, "10e2147483646")}} ] } }""";

        Assert.Empty(ExpressionImporter.Import(Parse(same)).Problems);
        Assert.Equal(
            "expression.children[1].condition: 'c' version 1 is defined twice, with different content",
            Assert.Single(ExpressionImporter.Import(Parse(different)).Problems).Message);
    }

    [Fact]
    public void Node_ids_longer_than_64_characters_are_not_put_on_problems()
    {
        var id = new string('i', 100_000);
        var result = ExpressionImporter.Import(Parse($$"""
            { "contextSchema": "s", "expression": { "kind": "rule", "id": "{{id}}", "rule": "r", "x": 1, "y": 2 } }
            """));

        Assert.Equal(2, result.Problems.Count);
        Assert.All(result.Problems, p => Assert.Null(p.NodeId));
    }

    [Fact]
    public void Node_ids_of_64_characters_are_put_on_problems()
    {
        var id = new string('i', 64);
        var result = ExpressionImporter.Import(Parse($$"""
            { "contextSchema": "s", "expression": { "kind": "rule", "id": "{{id}}", "rule": "r", "x": 1 } }
            """));

        Assert.Equal(id, Assert.Single(result.Problems).NodeId);
    }

    [Fact]
    public void Copies_of_a_condition_version_may_differ_in_member_order()
    {
        var json = """
            { "contextSchema": "s", "expression": { "kind": "and", "children": [
              { "kind": "condition", "order": 10, "condition": { "id": "c", "version": 1, "match": "all",
                "clauses": [ { "field": "a", "operator": "eq", "value": { "x": 1, "y": [ { "p": 1, "q": 2 } ] } } ] } },
              { "kind": "condition", "order": 20, "condition": { "clauses": [ { "value": { "y": [ { "q": 2, "p": 1 } ], "x": 1 }, "operator": "eq", "field": "a" } ],
                "match": "all", "version": 1, "id": "c" } } ] } }
            """;

        var result = ExpressionImporter.Import(Parse(json));

        Assert.Empty(result.Problems);
        Assert.Single(result.Conditions);
    }

    [Fact]
    public void Copies_of_a_condition_version_with_reordered_arrays_differ()
    {
        static string Copy(int order, string values) => $$"""
            { "kind": "condition", "order": {{order}}, "condition": { "id": "c", "version": 1, "match": "all", "clauses": [ { "field": "a", "operator": "in", "value": {{values}} } ] } }
            """;
        var json = $$"""{ "contextSchema": "s", "expression": { "kind": "and", "children": [ {{Copy(10, "[1, 2]")}}, {{Copy(20, "[2, 1]")}} ] } }""";

        Assert.Contains("defined twice", Assert.Single(ExpressionImporter.Import(Parse(json)).Problems).Message, StringComparison.Ordinal);
    }

    internal static string Nested(int depth) => string.Concat(Enumerable.Repeat("""{ "a": """, depth)) + "1" + new string('}', depth);

    private static JsonElement Parse(string json)
    {
        using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 256 });
        return document.RootElement.Clone();
    }
}
