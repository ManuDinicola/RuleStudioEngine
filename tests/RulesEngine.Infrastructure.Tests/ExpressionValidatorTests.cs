using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using RulesEngine.Application.Contexts;
using RulesEngine.Application.Definitions;
using RulesEngine.Application.Ports.Driven;
using RulesEngine.Application.Rules;
using RulesEngine.Application.Validation;
using RulesEngine.Domain;
using RulesEngine.Infrastructure.Configuration;
using RulesEngine.Infrastructure.Json;
using RulesEngine.Infrastructure.Tests.FakeRules;
using RulesEngine.Rules;

namespace RulesEngine.Infrastructure.Tests;

public sealed class ExpressionValidatorTests : IDisposable
{
    private static readonly ExpressionLimits Defaults = new(10, 200);

    private static readonly ContextSchemaDescriptor Loan =
        new("loan-application", "Loan application", typeof(LoanApplication));

    private static readonly ContextSchemaDescriptor Other = new("fake-input", "Fake input", typeof(FakeInput));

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
            "unknown rule 'no.such-rule'",
            ValidationCodes.RuleUnknown);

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
        AssertSingleError(
            Age("e", null, null), "e.parameters", "parameters are required", ValidationCodes.ParametersInvalid);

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

        AssertSingleError(
            Group("e", null, op, children),
            "e.children",
            message,
            op == LogicalOperator.Not ? ValidationCodes.NotSingleInput : ValidationCodes.GateMinInputs);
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

        var validation = Validator().Validate(root, Loan, new ExpressionLimits(MaxDepth: 3, MaxNodes: 200));

        Assert.Contains("depth of 3", Assert.Single(validation.Errors).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Over_the_node_limit_only_that_error_is_reported()
    {
        var binder = new CountingBinder();
        NodeDefinition[] unknown =
            [.. Enumerable.Range(1, 200).Select(i => Age($"e.children[{i}]", 1, """{ "minimumAge": -1 }"""))];

        var validation = new ExpressionValidator(
                _provider.GetRequiredService<IRuleRegistry>(), binder, new JsonRuleSchemaProvider())
            .Validate(Group("e", null, LogicalOperator.And, unknown), Loan, Defaults);

        Assert.Null(validation.Root);
        Assert.Equal(
            new ValidationError("e", "the expression has 201 nodes; the maximum is 200")
            {
                Code = ValidationCodes.LimitsExceeded,
            },
            Assert.Single(validation.Errors));
        Assert.Equal(0, binder.Calls);
    }

    [Fact]
    public void Ids_are_copied_to_the_tree()
    {
        var validation = Validate(
            Group("e", null, LogicalOperator.And, Guarantor("e.a", 10) with { Id = "n-a" }, Guarantor("e.b", 20))
            with
            { Id = "n-root" });

        var root = Assert.IsType<GroupNode>(validation.Root);
        Assert.Equal("n-root", root.Id);
        Assert.Equal(["n-a", null], root.Children.Select(child => child.Id));
    }

    [Fact]
    public void An_id_used_twice_anywhere_in_the_expression_is_an_error()
    {
        var validation = Validate(Group(
            "e",
            null,
            LogicalOperator.And,
            Guarantor("e.a", 10) with { Id = "x" },
            Group("e.b", 20, LogicalOperator.Not, Guarantor("e.b.c", 10) with { Id = "x" }),
            new UnreadableDefinition("e.d", 30) { Id = "x" }));

        Assert.Null(validation.Root);
        Assert.Equal(
            [Duplicate("e.b.c.id"), Duplicate("e.d.id")],
            validation.Errors);

        static ValidationError Duplicate(string location) =>
            new(location, "'x' is already used by another node")
            {
                Code = ValidationCodes.NodeIdDuplicate,
                NodeId = "x",
            };
    }

    [Fact]
    public void Ids_differing_only_in_case_are_distinct() =>
        Assert.Empty(Validate(Group(
            "e",
            null,
            LogicalOperator.And,
            Guarantor("e.a", 10) with { Id = "x" },
            Guarantor("e.b", 20) with { Id = "X" })).Errors);

    [Fact]
    public void Every_error_carries_its_code_and_the_id_of_its_node()
    {
        var validation = Validate(Group(
            "e",
            null,
            LogicalOperator.And,
            Rule("e.a", 10, "no.such-rule") with { Id = "n-unknown" },
            Age("e.b", 20, """{ "minimumAge": -1 }""") with { Id = "n-age" },
            Guarantor("e.c", null) with { Id = "n-no-order" },
            Guarantor("e.d", 20) with { Id = "n-same-order" },
            Group("e.f", 30, LogicalOperator.Not) with { Id = "n-not" },
            Group("e.g", 40, LogicalOperator.Xor) with { Id = "n-xor" }));

        Assert.Equal(
            [
                ("e.a.rule", ValidationCodes.RuleUnknown, "n-unknown"),
                ("e.b.parameters", ValidationCodes.ParametersInvalid, "n-age"),
                ("e.c.order", ValidationCodes.DefinitionInvalid, "n-no-order"),
                ("e.d.order", ValidationCodes.DefinitionInvalid, "n-same-order"),
                ("e.f.children", ValidationCodes.NotSingleInput, "n-not"),
                ("e.g.children", ValidationCodes.GateMinInputs, "n-xor"),
            ],
            validation.Errors.Select(error => (error.Location, error.Code, error.NodeId!))
                .OrderBy(error => error.Location, StringComparer.Ordinal));
    }

    [Fact]
    public void The_depth_error_carries_the_id_of_the_first_node_that_is_too_deep()
    {
        var root = Group("e", null, LogicalOperator.Not, Guarantor("e.c", 10) with { Id = "n-deep" })
            with
        { Id = "n-root" };

        var error = Assert.Single(Validator().Validate(root, Loan, new ExpressionLimits(1, 200)).Errors);

        Assert.Equal((ValidationCodes.LimitsExceeded, "n-deep"), (error.Code, error.NodeId));
    }

    [Fact]
    public void The_node_limit_error_carries_the_id_of_the_root()
    {
        var root = Wide(3) with { Id = "n-root" };

        var error = Assert.Single(Validator().Validate(root, Loan, new ExpressionLimits(10, 2)).Errors);

        Assert.Equal((ValidationCodes.LimitsExceeded, "n-root"), (error.Code, error.NodeId));
    }

    [Fact]
    public void A_rule_that_reads_another_context_schema_is_a_mismatch()
    {
        var root = Group(
            "e",
            null,
            LogicalOperator.And,
            Guarantor("e.a", 10) with { Id = "n-a" },
            Age("e.b", 20, """{ "minimumAge": -1 }"""));

        var validation = Validator().Validate(root, Other, Defaults);

        Assert.Null(validation.Root);
        Assert.Equal(
            new ValidationError(
                "e.a.rule", "rule 'loan.has-guarantor' reads context schema 'loan-application', not 'fake-input'")
            {
                Code = ValidationCodes.RuleInputMismatch,
                NodeId = "n-a",
            },
            validation.Errors[0]);
        // The parameters of a mismatched rule are still checked.
        Assert.Equal(
            [
                ("e.a.rule", "rule-input-mismatch"),
                ("e.b.rule", "rule-input-mismatch"),
                ("e.b.parameters", "parameters-invalid"),
            ],
            validation.Errors.Select(error => (error.Location, error.Code)));
    }

    [Fact]
    public void A_mismatch_alone_prevents_a_tree()
    {
        var validation = Validator().Validate(Guarantor("e", null), Other, Defaults);

        Assert.Null(validation.Root);
        Assert.Equal(ValidationCodes.RuleInputMismatch, Assert.Single(validation.Errors).Code);
    }

    [Fact]
    public void Without_a_known_schema_everything_else_is_still_checked()
    {
        var validation = Validator().Validate(
            Group("e", null, LogicalOperator.And, Guarantor("e.a", 10), Rule("e.b", 20, "no.such-rule")),
            null,
            Defaults);

        Assert.Equal("e.b.rule", Assert.Single(validation.Errors).Location);
    }

    private ExpressionValidator Validator() =>
        new(
            _provider.GetRequiredService<IRuleRegistry>(),
            _provider.GetRequiredService<IParameterBinder>(),
            new JsonRuleSchemaProvider());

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
        Validator().Validate(root, Loan, Defaults);

    private sealed class CountingBinder : IParameterBinder
    {
        public int Calls { get; private set; }

        public ParameterBinding Bind(RuleDescriptor rule, JsonElement? parameters)
        {
            Calls++;
            return new ParameterBinding(null, ["bad"]);
        }
    }

    private void AssertSingleError(
        NodeDefinition root, string location, string message, string code = ValidationCodes.DefinitionInvalid)
    {
        var validation = Validate(root);

        Assert.Null(validation.Root);
        Assert.Equal(new ValidationError(location, message) { Code = code }, Assert.Single(validation.Errors));
    }
}
