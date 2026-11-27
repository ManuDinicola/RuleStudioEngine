using RulesEngine.Domain;

namespace RulesEngine.Domain.Tests;

public sealed class GroupNodeTests
{
    [Fact]
    public void Children_are_stored_sorted_by_order()
    {
        var node = Tree.And(0, Tree.Rule(100, "a"), Tree.Rule(9, "b"), Tree.Rule(-5, "c"));

        Assert.Equal([-5, 9, 100], node.Children.Select(c => c.Order));
    }

    [Fact]
    public void Changing_the_source_list_does_not_change_the_node()
    {
        var source = new List<Node> { Tree.Rule(10, "a"), Tree.Rule(20, "b") };
        var node = new GroupNode(0, LogicalOperator.And, source);

        source.Add(Tree.Rule(30, "c"));
        source[0] = Tree.Rule(1, "z");

        Assert.Equal([10, 20], node.Children.Select(c => c.Order));
    }

    [Fact]
    public void Children_cannot_be_modified_through_the_node()
    {
        var node = Tree.And(0, Tree.Rule(10, "a"), Tree.Rule(20, "b"));
        var list = Assert.IsAssignableFrom<IList<Node>>(node.Children);

        Assert.Throws<NotSupportedException>(() => list[0] = Tree.Rule(1, "z"));
    }

    [Theory]
    [InlineData(LogicalOperator.And, 0)]
    [InlineData(LogicalOperator.And, 1)]
    [InlineData(LogicalOperator.Or, 0)]
    [InlineData(LogicalOperator.Or, 1)]
    [InlineData(LogicalOperator.Xor, 0)]
    [InlineData(LogicalOperator.Xor, 1)]
    [InlineData(LogicalOperator.Not, 0)]
    [InlineData(LogicalOperator.Not, 2)]
    public void Wrong_child_count_is_rejected(LogicalOperator op, int count)
    {
        Node[] children = [.. Enumerable.Range(1, count).Select(i => Tree.Rule(i, "a"))];

        Assert.Throws<ArgumentException>(() => new GroupNode(0, op, children));
    }

    [Fact]
    public void Duplicate_sibling_order_is_rejected() =>
        Assert.Throws<ArgumentException>(() => Tree.And(0, Tree.Rule(10, "a"), Tree.Rule(10, "b")));

    [Fact]
    public void Undefined_operator_is_rejected() =>
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new GroupNode(0, (LogicalOperator)99, [Tree.Rule(10, "a"), Tree.Rule(20, "b")]));
}
