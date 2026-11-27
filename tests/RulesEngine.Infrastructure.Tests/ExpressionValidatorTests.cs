using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using RulesEngine.Application;
using RulesEngine.Domain;
using RulesEngine.Rules;

namespace RulesEngine.Infrastructure.Tests;

public sealed class ExpressionValidatorTests : IDisposable
{
    private static readonly ExpressionLimits Defaults = new(10, 200);

    private readonly ServiceProvider _provider =
        new ServiceCollection().AddRules(typeof(MinimumAgeRule).Assembly).BuildServiceProvider();

    public void Dispose() => _provider.Dispose();

    [Fact]
    public void A_valid_definition_builds_the_tree_with_bound_parameters_and_sorted_children()
    {
        var validation = Validate(Group(
            "e",
            null,
            LogicalOperator.And,
            Group("e.c0", 20, LogicalOperator.Not, Guarantor("e.c0.c0", 10)),
            Age("e.c1", 10, """{ "minimumAge": 18 }""")));

        Assert.Empty(validation.Errors);
        var root = Assert.IsType<GroupNode>(validation.Root);
        Assert.Equal(LogicalOperator.And, root.Operator);
        Assert.Equal(0, root.Order);
        Assert.Equal([10, 20], root.Children.Select(child => child.Order));
        var age = Assert.IsType<RuleNode>(root.Children[0]);
        Assert.Equal("applicant.minimum-age", age.RuleId);
        Assert.Equal(new MinimumAgeParameters { MinimumAge = 18 }, age.Parameters);
    }

    [Fact]
    public void An_order_on_the_root_is_ignored()
    {
        var validation = Validate(Guarantor("e", 99));

        Assert.Empty(validation.Errors);
        Assert.Equal(0, validation.Root!.Order);
    }

    [Fact]
    public void An_unknown_rule_is_an_error() =>
        AssertSingleError(
            Rule("e", null, "no.such-rule"),
            "e.rule",
            "unknown rule 'no.such-rule'");

    [Fact]
    public void Invalid_parameters_are_reported_one_by_one()
    {
        var validation = Validate(Age("e", null, """{ "minimumAge": 151, "extra": 1 }"""));

        Assert.Null(validation.Root);
        Assert.Equal(2, validation.Errors.Count);
        Assert.All(validation.Errors, error => Assert.Equal("e.parameters", error.Location));
    }

    [Fact]
    public void Missing_parameters_are_an_error() =>
        AssertSingleError(Age("e", null, null), "e.parameters", "parameters are required");

    [Theory]
    [InlineData(LogicalOperator.And, 0, "'and' needs at least 2 children but has 0")]
    [InlineData(LogicalOperator.And, 1, "'and' needs at least 2 children but has 1")]
    [InlineData(LogicalOperator.Or, 0, "'or' needs at least 2 children but has 0")]
    [InlineData(LogicalOperator.Or, 1, "'or' needs at least 2 children but has 1")]
    [InlineData(LogicalOperator.Xor, 0, "'xor' needs at least 2 children but has 0")]
    [InlineData(LogicalOperator.Xor, 1, "'xor' needs at least 2 children but has 1")]
    [InlineData(LogicalOperator.Not, 0, "'not' needs exactly 1 child but has 0")]
    [InlineData(LogicalOperator.Not, 2, "'not' needs exactly 1 child but has 2")]
    public void Child_count_errors(LogicalOperator op, int count, string message)
    {
        NodeDefinition[] children =
            [.. Enumerable.Range(0, count).Select(i => Guarantor($"e.children[{i}]", i))];

        AssertSingleError(Group("e", null, op, children), "e.children", message);
    }

    [Fact]
    public void A_missing_order_is_an_error() =>
        AssertSingleError(
            Group("e", null, LogicalOperator.And, Guarantor("e.a", 10), Guarantor("e.b", null)),
            "e.b.order",
            "is required");

    [Fact]
    public void An_unreadable_order_is_not_also_reported_as_missing()
    {
        var unreadable = Guarantor("e.b", null) with { OrderIsUnreadable = true };

        var validation = Validate(Group("e", null, LogicalOperator.And, Guarantor("e.a", 10), unreadable));

        Assert.Empty(validation.Errors);
        Assert.Null(validation.Root);
    }

    [Fact]
    public void A_duplicate_sibling_order_is_an_error() =>
        AssertSingleError(
            Group("e", null, LogicalOperator.Or, Guarantor("e.a", 10), Guarantor("e.b", 10)),
            "e.b.order",
            "10 is already used by a sibling");

    [Fact]
    public void An_unreadable_node_counts_as_a_child_and_prevents_a_tree()
    {
        var validation = Validate(Group(
            "e", null, LogicalOperator.And, Guarantor("e.a", 10), new UnreadableDefinition("e.b", 20)));

        Assert.Empty(validation.Errors);
        Assert.Null(validation.Root);
    }

    [Fact]
    public void Missing_rule_ids_and_children_reported_by_the_reader_are_not_repeated()
    {
        var validation = Validate(Group(
            "e",
            null,
            LogicalOperator.And,
            new RuleDefinition("e.a", 10, null, null),
            new GroupDefinition("e.b", 20, LogicalOperator.Or, null)));

        Assert.Empty(validation.Errors);
        Assert.Null(validation.Root);
    }

    [Fact]
    public void All_errors_are_reported_together()
    {
        var validation = Validate(Group(
            "e",
            null,
            LogicalOperator.And,
            Rule("e.a", 10, "no.such-rule"),
            Age("e.b", 10, """{ "minimumAge": -1 }"""),
            Guarantor("e.c", null),
            Group("e.d", 40, LogicalOperator.Not)));

        Assert.Null(validation.Root);
        Assert.Equal(
            ["e.a.rule", "e.b.order", "e.b.parameters", "e.c.order", "e.d.children"],
            validation.Errors.Select(error => error.Location).Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData(10, true)]
    [InlineData(11, false)]
    public void Depth_is_limited_with_the_root_at_depth_one(int depth, bool valid)
    {
        var validation = Validate(Chain(depth));

        Assert.Equal(valid, validation.Errors.Count == 0);
        if (!valid)
        {
            Assert.Contains("depth", Assert.Single(validation.Errors).Message, StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData(200, true)]
    [InlineData(201, false)]
    public void The_number_of_nodes_is_limited_and_every_node_counts(int nodes, bool valid)
    {
        var validation = Validate(Wide(nodes));

        Assert.Equal(valid, validation.Errors.Count == 0);
        if (!valid)
        {
            Assert.Contains("201 nodes", Assert.Single(validation.Errors).Message, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void The_depth_limit_is_reported_once_and_custom_limits_apply()
    {
        var root = Group("e", null, LogicalOperator.And, Chain(5, "e.a", 10), Chain(5, "e.b", 20));

        var validation = Validator().Validate(root, new ExpressionLimits(MaxDepth: 3, MaxNodes: 200));

        Assert.Contains("depth of 3", Assert.Single(validation.Errors).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Over_the_node_limit_only_that_error_is_reported()
    {
        var binder = new CountingBinder();
        NodeDefinition[] unknown =
            [.. Enumerable.Range(1, 200).Select(i => Age($"e.children[{i}]", 1, """{ "minimumAge": -1 }"""))];

        var validation = new ExpressionValidator(_provider.GetRequiredService<IRuleRegistry>(), binder)
            .Validate(Group("e", null, LogicalOperator.And, unknown), Defaults);

        Assert.Null(validation.Root);
        Assert.Equal(
            new ValidationError("e", "the expression has 201 nodes; the maximum is 200"),
            Assert.Single(validation.Errors));
        Assert.Equal(0, binder.Calls);
    }

    private ExpressionValidator Validator() =>
        new(_provider.GetRequiredService<IRuleRegistry>(), _provider.GetRequiredService<IParameterBinder>());

    /// <summary>A path of <paramref name="depth"/> nodes: negations ending in a rule.</summary>
    private static NodeDefinition Chain(int depth, string location = "e", int? order = null) =>
        depth == 1
            ? Guarantor(location, order ?? 10)
            : Group(location, order, LogicalOperator.Not, Chain(depth - 1, location + ".c", 10));

    /// <summary>An 'and' with <paramref name="nodes"/> nodes in total.</summary>
    private static GroupDefinition Wide(int nodes) =>
        Group(
            "e",
            null,
            LogicalOperator.And,
            [.. Enumerable.Range(1, nodes - 1).Select(i => Guarantor($"e.children[{i}]", i))]);

    private static GroupDefinition Group(
        string location, int? order, LogicalOperator op, params NodeDefinition[] children) =>
        new(location, order, op, children);

    private static RuleDefinition Rule(string location, int? order, string id, string? parameters = null) =>
        new(location, order, id, parameters is null ? null : JsonElement.Parse(parameters));

    private static RuleDefinition Guarantor(string location, int? order) => Rule(location, order, "loan.has-guarantor");

    private static RuleDefinition Age(string location, int? order, string? parameters) =>
        Rule(location, order, "applicant.minimum-age", parameters);

    private ExpressionValidation Validate(NodeDefinition root) =>
        new ExpressionValidator(
                _provider.GetRequiredService<IRuleRegistry>(), _provider.GetRequiredService<IParameterBinder>())
            .Validate(root, Defaults);

    private sealed class CountingBinder : IParameterBinder
    {
        public int Calls { get; private set; }

        public ParameterBinding Bind(RuleDescriptor rule, JsonElement? parameters)
        {
            Calls++;
            return new ParameterBinding(null, ["bad"]);
        }
    }

    private void AssertSingleError(NodeDefinition root, string location, string message)
    {
        var validation = Validate(root);

        Assert.Null(validation.Root);
        Assert.Equal(new ValidationError(location, message), Assert.Single(validation.Errors));
    }
}
