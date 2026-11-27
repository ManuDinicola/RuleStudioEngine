using RulesEngine.Domain;

namespace RulesEngine.Domain.Tests;

public sealed class NullGuardTests
{
    [Fact]
    public void Null_child_is_rejected() =>
        Assert.Throws<ArgumentException>(() => Tree.And(0, Tree.Rule(10, "a"), null!));

    [Fact]
    public void Rule_node_rejects_null_id() =>
        Assert.ThrowsAny<ArgumentException>(() => new RuleNode(0, null!, new object()));

    [Fact]
    public void Rule_node_rejects_null_parameters() =>
        Assert.ThrowsAny<ArgumentException>(() => new RuleNode(0, "a", null!));
}
