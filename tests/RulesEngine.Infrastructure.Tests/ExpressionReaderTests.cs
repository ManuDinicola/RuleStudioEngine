using System.Text.Json;
using RulesEngine.Application;
using RulesEngine.Domain;

namespace RulesEngine.Infrastructure.Tests;

public sealed class ExpressionReaderTests
{
    private const string Leaf = """{ "kind": "rule", "order": 10, "rule": "a" }""";

    [Theory]
    [InlineData("and", LogicalOperator.And)]
    [InlineData("or", LogicalOperator.Or)]
    [InlineData("xor", LogicalOperator.Xor)]
    [InlineData("not", LogicalOperator.Not)]
    public void Each_group_kind_is_read(string kind, LogicalOperator expected)
    {
        var read = Read($$"""{ "kind": "{{kind}}", "order": 5, "children": [ {{Leaf}} ] }""");

        Assert.Empty(read.Errors);
        var group = Assert.IsType<GroupDefinition>(read.Root);
        Assert.Equal(expected, group.Operator);
        Assert.Equal(5, group.Order);
        var child = Assert.IsType<RuleDefinition>(Assert.Single(group.Children!));
        Assert.Equal("e.children[0]", child.Location);
        Assert.Equal("a", child.RuleId);
        Assert.Equal(10, child.Order);
        Assert.Null(child.Parameters);
    }

    [Fact]
    public void Parameters_outlive_the_parsed_document()
    {
        ExpressionRead read;
        using (var document = JsonDocument.Parse("""{ "kind": "rule", "rule": "a", "parameters": { "x": 1 } }"""))
        {
            read = new JsonExpressionReader().Read(document.RootElement, "e");
        }

        var rule = Assert.IsType<RuleDefinition>(read.Root);
        Assert.Equal(1, rule.Parameters!.Value.GetProperty("x").GetInt32());
        Assert.Null(rule.Order);
        Assert.False(rule.OrderIsUnreadable);
    }

    [Theory]
    [InlineData("5", "e", "must be a JSON object")]
    [InlineData("""{ "rule": "a" }""", "e.kind", "is required")]
    [InlineData("""{ "kind": "nand" }""", "e.kind", "must be one of 'rule', 'and', 'or', 'xor', 'not'")]
    [InlineData("""{ "kind": "And", "children": [] }""", "e.kind", "must be one of 'rule', 'and', 'or', 'xor', 'not'")]
    [InlineData("""{ "kind": 1 }""", "e.kind", "must be one of 'rule', 'and', 'or', 'xor', 'not'")]
    [InlineData("""{ "kind": "rule", "rule": "a", "order": "10" }""", "e.order", "must be a whole number")]
    [InlineData("""{ "kind": "rule", "rule": "a", "order": 1.5 }""", "e.order", "must be a whole number")]
    [InlineData("""{ "kind": "rule", "rule": "a", "order": null }""", "e.order", "must be a whole number")]
    [InlineData("""{ "kind": "rule", "rule": "a", "order": 99999999999 }""", "e.order", "must be a whole number")]
    [InlineData("""{ "kind": "rule" }""", "e.rule", "is required")]
    [InlineData("""{ "kind": "rule", "rule": 1 }""", "e.rule", "must be a non-empty string")]
    [InlineData("""{ "kind": "rule", "rule": " " }""", "e.rule", "must be a non-empty string")]
    [InlineData("""{ "kind": "and" }""", "e.children", "is required")]
    [InlineData("""{ "kind": "and", "children": {} }""", "e.children", "must be an array")]
    [InlineData("""{ "kind": "rule", "rule": "a", "oder": 1 }""", "e.oder", "is not a known field")]
    [InlineData("""{ "kind": "rule", "rule": "a", "children": [] }""", "e.children", "is not a known field")]
    [InlineData("""{ "kind": "and", "children": [], "parameters": {} }""", "e.parameters", "is not a known field")]
    [InlineData("""{ "kind": "rule", "rule": "a", "Order": 1 }""", "e.Order", "is not a known field")]
    [InlineData("""{ "kind": "rule", "rule": "a", "rule": "b" }""", "e.rule", "appears more than once")]
    public void A_format_error_is_reported_with_its_location(string json, string location, string message)
    {
        var read = Read(json);

        Assert.Equal(new ValidationError(location, message), Assert.Single(read.Errors));
    }

    [Fact]
    public void An_unreadable_order_is_marked()
    {
        var read = Read("""{ "kind": "rule", "rule": "a", "order": "x" }""");

        Assert.True(read.Root.OrderIsUnreadable);
    }

    [Fact]
    public void A_node_of_unknown_kind_keeps_its_order()
    {
        var read = Read("""{ "kind": "nand", "order": 7 }""");

        Assert.Equal(7, Assert.IsType<UnreadableDefinition>(read.Root).Order);
    }

    [Fact]
    public void Reading_continues_after_an_error()
    {
        var read = Read(
            """{ "kind": "and", "children": [ 1, { "kind": "nand" }, { "kind": "rule" }, { "kind": "rule", "rule": "a" } ] }""");

        Assert.Equal(
            ["e.children[0]", "e.children[1].kind", "e.children[2].rule"],
            read.Errors.Select(error => error.Location));
        Assert.Equal(4, Assert.IsType<GroupDefinition>(read.Root).Children!.Count);
    }

    private static ExpressionRead Read(string json) => new JsonExpressionReader().Read(JsonElement.Parse(json), "e");
}
