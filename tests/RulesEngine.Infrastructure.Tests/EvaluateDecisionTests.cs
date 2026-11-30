using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RulesEngine.Application.Evaluation;
using RulesEngine.Application.Ports.Driven;
using RulesEngine.Application.Validation;
using RulesEngine.Domain;
using RulesEngine.Infrastructure.Configuration;
using RulesEngine.Infrastructure.Tests.FakeRules;
using RulesEngine.Rules;

namespace RulesEngine.Infrastructure.Tests;

public sealed class EvaluateDecisionTests : IAsyncLifetime
{
    private static readonly ExpressionLimits Limits = new(10, 200);

    private const string SpecContext = """
        {
          "applicant": { "age": 34, "countryCode": "FR", "isBlacklisted": false },
          "amount": 25000,
          "hasGuarantor": true
        }
        """;

    private const string UnderAge = """{ "applicant": { "age": 17, "countryCode": "BE" }, "amount": 1 }""";

    private readonly RuleSetFolder _folder = new();
    private readonly ListLoggerProvider _logs = new();
    private IHost _host = null!;

    public async ValueTask InitializeAsync()
    {
        _folder.Write("loan.v3.json", SampleRuleSet.Json);
        _folder.Write("other.json", RuleSetFolder.Json("other", 1));
        _folder.Write("other.v2.json", RuleSetFolder.Json("other", 2, "applicant.is-blacklisted"));
        _host = RuleSetHost.Build(_folder.Root, _logs);
        await _host.StartAsync(TestContext.Current.CancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        await _host.StopAsync(CancellationToken.None);
        _host.Dispose();
        _logs.Dispose();
        _folder.Dispose();
    }

    [Fact]
    public async Task The_sample_rule_set_gives_the_spec_trace()
    {
        var decision = Assert.IsType<DecisionMade>(await ExecuteAsync(Request("loan-eligibility", SpecContext)));

        Assert.True(decision.Decision);
        Assert.Equal("loan-eligibility", decision.RuleSetId);
        Assert.Equal(3, decision.RuleSetVersion);
        Assert.Equal(
            ["/", "/10", "/20", "/20/10", "/20/20", "/30", "/30/10"],
            decision.Trace.Select(entry => entry.Path));
        Assert.Equal("FR is not in [BE, LU, NL]", decision.Trace[3].Reason);
    }

    [Theory]
    [InlineData(null, 2)]
    [InlineData(1, 1)]
    public async Task The_highest_version_is_the_default(int? requested, int used)
    {
        var request = Request("other", SpecContext) with { RuleSetVersion = requested };

        var decision = Assert.IsType<DecisionMade>(await ExecuteAsync(request));

        Assert.Equal(used, decision.RuleSetVersion);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData(EvaluationMode.ShortCircuit, true)]
    [InlineData(EvaluationMode.Full, false)]
    public async Task The_requested_mode_overrides_the_rule_sets(EvaluationMode? mode, bool skips)
    {
        var request = Request("loan-eligibility", UnderAge) with { Mode = mode };

        var decision = Assert.IsType<DecisionMade>(await ExecuteAsync(request));

        Assert.False(decision.Decision);
        Assert.Equal(skips, decision.Trace.Any(entry => entry.Result == TraceResult.Skipped));
    }

    [Fact]
    public async Task An_inline_expression_has_no_rule_set_id_or_version()
    {
        var request = Inline("""{ "kind": "rule", "rule": "loan.has-guarantor" }""", SpecContext);

        var decision = Assert.IsType<DecisionMade>(await ExecuteAsync(request));

        Assert.True(decision.Decision);
        Assert.Null(decision.RuleSetId);
        Assert.Null(decision.RuleSetVersion);
    }

    [Fact]
    public async Task Format_and_validation_errors_of_an_inline_expression_are_reported_together()
    {
        var request = Inline(
            """
            { "kind": "and", "children": [
              { "kind": "rule", "order": 10, "rule": "no.such-rule" },
              { "kind": "nand", "order": 20 },
              { "kind": "rule", "order": 10, "rule": "loan.has-guarantor" } ] }
            """,
            SpecContext);

        var outcome = Assert.IsType<ExpressionInvalid>(await ExecuteAsync(request));

        Assert.Equal(
            [
                "expression.children[0].rule",
                "expression.children[1].kind",
                "expression.children[2].order",
            ],
            outcome.Errors.Select(error => error.Location).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task An_oversized_inline_expression_gets_only_the_limit_error()
    {
        var children = string.Join(",", Enumerable.Repeat("""{ "kind": "nand" }""", 300));
        var request = Inline($$"""{ "kind": "and", "children": [ {{children}} ] }""", SpecContext);

        var outcome = Assert.IsType<ExpressionInvalid>(await ExecuteAsync(request));

        Assert.Contains("301 nodes", Assert.Single(outcome.Errors).Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("unknown", null)]
    [InlineData("other", 3)]
    public async Task An_unknown_rule_set_or_version_is_not_found(string id, int? version)
    {
        var request = Request(id, SpecContext) with { RuleSetVersion = version };

        Assert.IsType<RuleSetNotFound>(await ExecuteAsync(request));
    }

    [Fact]
    public async Task A_bad_context_lists_every_rule_of_the_tree_that_needs_the_field()
    {
        var request = Request(
            "loan-eligibility", """{ "applicant": { "countryCode": "BE" }, "amount": 1 }""");

        var outcome = Assert.IsType<ContextInvalid>(await ExecuteAsync(request));

        var error = Assert.Single(outcome.Errors);
        Assert.Equal("applicant.age", error.Field);
        Assert.Equal(
            ["applicant.minimum-age", "applicant.country-in", "loan.has-guarantor", "applicant.is-blacklisted"],
            error.RuleIds);
    }

    [Fact]
    public async Task The_context_is_bound_to_the_whole_schema_even_for_fields_no_rule_reads()
    {
        // 'loan.has-guarantor' never reads the amount, which the schema requires.
        var request = Inline(
            """{ "kind": "rule", "rule": "loan.has-guarantor" }""",
            """{ "applicant": { "age": 30, "countryCode": "BE" } }""");

        var outcome = Assert.IsType<ContextInvalid>(await ExecuteAsync(request));

        var error = Assert.Single(outcome.Errors);
        Assert.Equal("amount", error.Field);
        Assert.Equal(["loan.has-guarantor"], error.RuleIds);
    }

    [Theory]
    [InlineData("loan-application", "amount,applicant")]
    [InlineData("fake-input", "value")]
    public async Task A_tree_without_rules_still_binds_the_schema_of_its_rule_set(string schema, string fields)
    {
        using var host = await StartWithTwoSchemasAsync();
        var useCase = ActivatorUtilities.CreateInstance<EvaluateDecision>(
            host.Services, new RuleLessProvider(schema));

        var outcome = Assert.IsType<ContextInvalid>(await useCase.ExecuteAsync(
            Request("rule-less", "{ }"), Limits, TestContext.Current.CancellationToken));

        Assert.Equal(
            fields.Split(','),
            outcome.Errors.Select(error => error.Field).Order(StringComparer.Ordinal));
        Assert.All(outcome.Errors, error => Assert.Empty(error.RuleIds));
    }

    [Fact]
    public async Task An_inline_expression_with_an_unknown_schema_is_invalid_with_its_other_errors()
    {
        var request = Inline("""{ "kind": "rule", "rule": "no.such-rule" }""", "{ }") with
        {
            ContextSchema = "no-such-schema",
        };

        var outcome = Assert.IsType<ExpressionInvalid>(await ExecuteAsync(request));

        Assert.Equal(
            [
                ("contextSchema", "definition-invalid", "unknown context schema 'no-such-schema'"),
                ("expression.rule", "rule-unknown", "unknown rule 'no.such-rule'"),
            ],
            outcome.Errors.Select(error => (error.Location, error.Code, error.Message)));
    }

    [Fact]
    public async Task An_unknown_schema_is_reported_even_when_the_expression_is_over_the_node_limit()
    {
        var children = string.Join(",", Enumerable.Repeat("""{ "kind": "nand" }""", 300));
        var request = Inline($$"""{ "kind": "and", "children": [ {{children}} ] }""", "{ }") with
        {
            ContextSchema = "no-such-schema",
        };

        var outcome = Assert.IsType<ExpressionInvalid>(await ExecuteAsync(request));

        Assert.Equal(["contextSchema", "expression"], outcome.Errors.Select(error => error.Location));
    }

    [Fact]
    public async Task An_inline_expression_without_a_context_schema_is_a_programming_error()
    {
        var request = Inline("""{ "kind": "rule", "rule": "loan.has-guarantor" }""", SpecContext) with
        {
            ContextSchema = null,
        };

        await Assert.ThrowsAsync<ArgumentException>(async () => await ExecuteAsync(request));
    }

    [Fact]
    public async Task An_inline_rule_of_another_schema_is_a_mismatch()
    {
        using var host = await StartWithTwoSchemasAsync();
        var request = Inline("""{ "kind": "rule", "rule": "loan.has-guarantor" }""", "{ }") with
        {
            ContextSchema = "fake-input",
        };

        var outcome = Assert.IsType<ExpressionInvalid>(await ActivatorUtilities
            .CreateInstance<EvaluateDecision>(host.Services)
            .ExecuteAsync(request, Limits, TestContext.Current.CancellationToken));

        var error = Assert.Single(outcome.Errors);
        Assert.Equal(("expression.rule", "rule-input-mismatch"), (error.Location, error.Code));
    }

    [Fact]
    public async Task A_missing_context_is_invalid()
    {
        var request = new EvaluationRequest("other", null, null, default, null);

        var outcome = Assert.IsType<ContextInvalid>(await ExecuteAsync(request));

        Assert.Equal("", Assert.Single(outcome.Errors).Field);
    }

    [Fact]
    public async Task The_rule_set_is_looked_up_once()
    {
        var provider = new ChangingProvider();
        var useCase = ActivatorUtilities.CreateInstance<EvaluateDecision>(_host.Services, provider);

        var decision = Assert.IsType<DecisionMade>(await useCase.ExecuteAsync(
            Request("changing", SpecContext), Limits, TestContext.Current.CancellationToken));

        Assert.Equal(1, provider.Lookups);
        Assert.Equal(1, decision.RuleSetVersion);
        Assert.Equal("loan.has-guarantor", Assert.Single(decision.Trace).Node);
    }

    /// <summary>A host that also knows the context schema <c>fake-input</c>, which no sample rule reads.</summary>
    private async Task<IHost> StartWithTwoSchemasAsync()
    {
        var host = RuleSetHost.Build(
            _folder.Root,
            _logs,
            configure: services => services.AddRules(
                [.. typeof(MinimumAgeRule).Assembly.GetTypes(), typeof(FakeInput)]));
        await host.StartAsync(TestContext.Current.CancellationToken);
        return host;
    }

    private static EvaluationRequest Request(string id, string context) =>
        new(id, null, null, JsonElement.Parse(context), null);

    private static EvaluationRequest Inline(string expression, string context) =>
        new(null, null, JsonElement.Parse(expression), JsonElement.Parse(context), null)
        {
            ContextSchema = "loan-application",
        };

    private ValueTask<EvaluationOutcome> ExecuteAsync(EvaluationRequest request) =>
        ActivatorUtilities.CreateInstance<EvaluateDecision>(_host.Services)
            .ExecuteAsync(request, Limits, TestContext.Current.CancellationToken);

    /// <summary>A node that is not a rule. Binding fails before the evaluator would reject it.</summary>
    private sealed record RuleLessNode() : Node(0);

    private sealed class RuleLessProvider(string contextSchema) : IRuleSetProvider
    {
        public IReadOnlyList<RuleSet> RuleSets => [];

        public bool IsLoaded => true;

        public bool TryGet(string id, int? version, [NotNullWhen(true)] out RuleSet? ruleSet)
        {
            ruleSet = new RuleSet(id, 1, null, EvaluationMode.ShortCircuit, new RuleLessNode(), contextSchema);
            return true;
        }

        public bool TryGetDefinition(string id, int? version, out JsonElement definition) =>
            throw new NotSupportedException();

        public bool IsUnavailable(string id, int? version) => false;
    }

    /// <summary>Returns a different version on every lookup, as a reload between two lookups would.</summary>
    private sealed class ChangingProvider : IRuleSetProvider
    {
        public int Lookups { get; private set; }

        public IReadOnlyList<RuleSet> RuleSets => [];

        public bool IsLoaded => true;

        public bool TryGet(string id, int? version, [NotNullWhen(true)] out RuleSet? ruleSet)
        {
            Lookups++;
            var rule = Lookups == 1 ? "loan.has-guarantor" : "applicant.is-blacklisted";
            ruleSet = new RuleSet(
                id,
                Lookups,
                null,
                EvaluationMode.ShortCircuit,
                new RuleNode(0, rule, new NoParameters()),
                "loan-application");
            return true;
        }

        public bool TryGetDefinition(string id, int? version, out JsonElement definition) =>
            throw new NotSupportedException();

        public bool IsUnavailable(string id, int? version) => false;
    }
}
