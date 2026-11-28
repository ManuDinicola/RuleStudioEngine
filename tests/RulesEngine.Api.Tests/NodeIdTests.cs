using System.Net;
using System.Text.Json;
using RulesEngine.Domain;

namespace RulesEngine.Api.Tests;

/// <summary>Node ids and error codes as clients see them.</summary>
public sealed class NodeIdTests
{
    private const string Validate = "/api/v1/rulesets/validate";

    // The 'or' is decided by its first child, so its other children are skipped.
    private const string WithIds = """
        { "kind": "or", "id": "n-root", "children": [
          { "kind": "rule", "id": "n-first", "order": 10, "rule": "loan.has-guarantor" },
          { "kind": "not", "id": "n-not", "order": 20, "children": [
            { "kind": "rule", "id": "n-inner", "order": 10, "rule": "applicant.is-blacklisted" } ] },
          { "kind": "rule", "order": 30, "rule": "loan.has-guarantor" } ] }
        """;

    [Fact]
    public async Task The_trace_returns_each_node_id_and_has_no_member_for_a_node_without_one()
    {
        using var api = new TestApi();

        var response = await api.PostAsync(
            Requests.Evaluations,
            $$"""
            { {{Requests.Schema}}, "expression": {{WithIds}}, "context": {{Requests.Context}},
              "options": { "evaluationMode": "ShortCircuit", "includeTrace": true } }
            """);

        Assert.True(response.Status == HttpStatusCode.OK, response.Text);
        var trace = response.Json.GetProperty("trace").EnumerateArray().ToList();
        Assert.Equal(
            ["n-root", "n-first", "n-not", "n-inner", null],
            trace.Select(entry => entry.TryGetProperty("nodeId", out var id) ? id.GetString() : null));
        Assert.Equal(
            ["Satisfied", "Satisfied", "Skipped", "Skipped", "Skipped"],
            trace.Select(entry => entry.GetProperty("result").GetString()));
        Assert.False(trace[^1].TryGetProperty("nodeId", out _));
    }

    [Fact]
    public async Task The_example_of_the_spec_has_no_node_id_member()
    {
        using var api = new TestApi();

        var response = await api.PostAsync(Requests.Evaluations, Requests.Spec);

        Assert.Equal(HttpStatusCode.OK, response.Status);
        Assert.DoesNotContain("nodeId", response.Text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""{ "kind": "rule", "id": "n", "rule": "no.such-rule" }""", "rule-unknown")]
    [InlineData("""{ "kind": "rule", "id": "n", "rule": "applicant.minimum-age" }""", "parameters-invalid")]
    [InlineData(
        """{ "kind": "rule", "id": "n", "rule": "applicant.minimum-age", "parameters": { "minimumAge": -1 } }""",
        "parameters-invalid")]
    [InlineData("""{ "kind": "and", "id": "n", "children": [] }""", "gate-min-inputs")]
    [InlineData("""{ "kind": "not", "id": "n", "children": [] }""", "not-single-input")]
    [InlineData("""{ "kind": "rule", "id": "n", "rule": "loan.has-guarantor", "x": 1 }""", "definition-invalid")]
    [InlineData(
        """
        { "kind": "and", "children": [
          { "kind": "rule", "id": "n", "order": 10, "rule": "loan.has-guarantor" },
          { "kind": "rule", "id": "n", "order": 20, "rule": "loan.has-guarantor" } ] }
        """,
        "node-id-duplicate")]
    public async Task Both_validation_and_evaluation_report_the_code_and_the_node_id(string expression, string code)
    {
        using var api = new TestApi();

        var validation = await api.PostAsync(
            Validate, $$"""{ "id": "x", "version": 1, {{Requests.Schema}}, "expression": {{expression}} }""");
        var evaluation = await api.PostAsync(Requests.Evaluations, Requests.Inline(expression));

        AssertError(validation.Json.GetProperty("errors"), code, "n");
        AssertError(
            evaluation.AssertProblem(HttpStatusCode.UnprocessableEntity, "expression-invalid").GetProperty("errors"),
            code,
            "n");
    }

    [Theory]
    [InlineData("MaxDepth", "1", "n-child")]
    [InlineData("MaxNodes", "1", "n-root")]
    public async Task A_broken_limit_has_its_code_and_node_id(string setting, string value, string nodeId)
    {
        // The limit applies to loaded files too, so this service needs a folder that fits it.
        using var folder = new TempRuleSets();
        folder.Add("small.json", "small", 1);
        using var api = new TestApi().With(setting, value).With("RuleSetsPath", folder.Path);

        var response = await api.PostAsync(
            Validate,
            """
            { "id": "x", "version": 1, "contextSchema": "loan-application",
              "expression": { "kind": "not", "id": "n-root", "children": [
              { "kind": "rule", "id": "n-child", "order": 10, "rule": "loan.has-guarantor" } ] } }
            """);

        AssertError(response.Json.GetProperty("errors"), "limits-exceeded", nodeId);
    }

    [Fact]
    public async Task An_error_outside_a_node_has_a_code_and_no_node_id_member()
    {
        using var api = new TestApi();

        var response = await api.PostAsync(
            Validate,
            """
            { "version": 1, "contextSchema": "loan-application",
              "expression": { "kind": "rule", "rule": "loan.has-guarantor" } }
            """);

        var error = Assert.Single(response.Json.GetProperty("errors").EnumerateArray());
        Assert.Equal("definition-invalid", error.GetProperty("code").GetString());
        Assert.False(error.TryGetProperty("nodeId", out _));
    }

    [Theory]
    [InlineData("""{ "kind": "rule", "id": "n-broken", "rule": "loan.has-guarantor" }""", "n-broken")]
    [InlineData("""{ "kind": "rule", "rule": "loan.has-guarantor" }""", null)]
    public async Task A_rule_failure_carries_the_node_id_when_the_node_has_one(string expression, string? expected)
    {
        using var api = new TestApi();
        api.Rules.Replacements["loan.has-guarantor"] =
            _ => ValueTask.FromException<RuleOutcome>(new InvalidOperationException());

        var response = await api.PostAsync(Requests.Evaluations, Requests.Inline(expression));

        var problem = response.AssertProblem(HttpStatusCode.InternalServerError, "rule-failed");
        Assert.Equal(expected is not null, problem.TryGetProperty("nodeId", out var nodeId));
        if (expected is not null)
        {
            Assert.Equal(expected, nodeId.GetString());
        }
    }

    private static void AssertError(JsonElement errors, string code, string nodeId)
    {
        var error = Assert.Single(errors.EnumerateArray());
        Assert.Equal(code, error.GetProperty("code").GetString());
        Assert.Equal(nodeId, error.GetProperty("nodeId").GetString());
    }
}
