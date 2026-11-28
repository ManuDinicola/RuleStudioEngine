using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using RuleStudio.Application.Engine;
using RuleStudio.Application.Graphs;

namespace RuleStudio.Api.Tests.Engine;

/// <summary>Validation and inline evaluation against the real engine.</summary>
public sealed class EngineClientTests
{
    private const string Expression = """
        { "id": "n-and", "kind": "and", "children": [
          { "id": "n-adult", "kind": "condition", "order": 10, "condition": { "id": "adult", "version": 1, "match": "all",
              "clauses": [ { "field": "applicant.age", "operator": "gte", "value": 18 } ] } },
          { "id": "n-or", "kind": "or", "order": 20, "children": [
            { "id": "n-country", "kind": "rule", "order": 10, "rule": "applicant.country-in",
              "parameters": { "countries": ["BE"] } },
            { "id": "n-guarantor", "kind": "rule", "order": 20, "rule": "loan.has-guarantor" } ] } ] }
        """;

    private const string Context = """
        { "applicant": { "age": 34, "countryCode": "FR", "isBlacklisted": false }, "amount": 1, "hasGuarantor": true }
        """;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_valid_definition_has_no_problems()
    {
        await using var engine = new EngineInMemory();

        Assert.Empty(await engine.Client.ValidateAsync(Definition(Node(Expression)), Ct));
    }

    [Fact]
    public async Task Validation_errors_become_problems_with_the_engine_code_and_node_id()
    {
        await using var engine = new EngineInMemory();
        var expression = Node("""{ "id": "n-x", "kind": "rule", "rule": "applicant.unknown" }""");

        var problem = Assert.Single(await engine.Client.ValidateAsync(Definition(expression), Ct));

        Assert.Equal("rule-unknown", problem.Code);
        Assert.Equal(ProblemSeverities.Error, problem.Severity);
        Assert.Equal("n-x", problem.NodeId);
        Assert.StartsWith("expression", problem.Message, StringComparison.Ordinal);
    }

    // 90 levels of nodes are far past the default JSON depth of 64.
    [Fact]
    public async Task A_deep_expression_reaches_the_engine()
    {
        await using var engine = new EngineInMemory();
        var expression = Node("""{ "id": "n-leaf", "kind": "rule", "rule": "loan.has-guarantor" }""");
        for (var level = 0; level < 90; level++)
        {
            expression["order"] = 10;
            expression = new JsonObject
            {
                ["id"] = $"n-{level}",
                ["kind"] = "not",
                ["children"] = new JsonArray(expression),
            };
        }

        var problems = await engine.Client.ValidateAsync(Definition(expression), Ct);
        var evaluation = await engine.Client.EvaluateAsync("loan-application", expression, Element(Context), Ct);

        Assert.Contains(problems, problem => problem.Code == "limits-exceeded");
        var invalid = Assert.IsType<EngineExpressionInvalid>(evaluation);
        Assert.Contains(invalid.Problems, problem => problem.Code == "limits-exceeded");
    }

    [Fact]
    public async Task An_evaluation_gives_the_decision_and_a_result_for_every_node()
    {
        await using var engine = new EngineInMemory();

        var evaluation = await engine.Client.EvaluateAsync(
            "loan-application", Node(Expression), Element(Context), Ct);

        var decision = Assert.IsType<EngineDecision>(evaluation);
        Assert.True(decision.Decision);
        Assert.True(decision.DurationMs >= 0);
        Assert.Equal(
            [
                ("n-and", "Satisfied"), ("n-adult", "Satisfied"), ("n-or", "Satisfied"),
                ("n-country", "NotSatisfied"), ("n-guarantor", "Satisfied"),
            ],
            decision.Nodes.Select(node => (node.NodeId, node.Result)));
        Assert.NotNull(decision.Nodes[3].Reason);
        Assert.Equal(["/api/v1/evaluations"], engine.Requests);
    }

    [Fact]
    public async Task Evaluation_is_full_even_when_the_first_child_decides()
    {
        await using var engine = new EngineInMemory();
        var context = Element(Context.Replace("34", "12", StringComparison.Ordinal));

        var evaluation = await engine.Client.EvaluateAsync("loan-application", Node(Expression), context, Ct);

        var decision = Assert.IsType<EngineDecision>(evaluation);
        Assert.False(decision.Decision);
        Assert.Equal(5, decision.Nodes.Count);
        Assert.DoesNotContain(decision.Nodes, node => node.Result == "Skipped");
    }

    [Fact]
    public async Task A_failing_rule_names_its_node()
    {
        await using var engine = new EngineInMemory(failingRule: "loan.has-guarantor");

        var evaluation = await engine.Client.EvaluateAsync(
            "loan-application", Node(Expression), Element(Context), Ct);

        Assert.Equal(new EngineRuleFailure("loan.has-guarantor", "n-guarantor"), evaluation);
    }

    [Theory]
    [InlineData("""{ "applicant": { "countryCode": "FR" }, "amount": 1 }""", "applicant.age")]
    [InlineData("""[ 1 ]""", "")]
    [InlineData("null", "")]
    public async Task An_unusable_context_is_reported_with_its_errors(string context, string field)
    {
        await using var engine = new EngineInMemory();

        var evaluation = await engine.Client.EvaluateAsync(
            "loan-application", Node(Expression), Element(context), Ct);

        var invalid = Assert.IsType<EngineContextInvalid>(evaluation);
        Assert.Contains(invalid.Errors, error => error.Field == field && error.Message.Length > 0);
    }

    // The engine refuses these before it looks at the context itself.
    [Theory]
    [InlineData("""{ "amount": 1, "amount": 2 }""")]
    [InlineData("""{ "amount": "\ud800" }""")]
    public async Task A_context_the_engine_cannot_read_is_an_invalid_context(string context)
    {
        await using var engine = new EngineInMemory();
        using var document = JsonDocument.Parse(context);

        var evaluation = await engine.Client.EvaluateAsync(
            "loan-application", Node(Expression), document.RootElement.Clone(), Ct);

        Assert.NotEmpty(Assert.IsType<EngineContextInvalid>(evaluation).Errors);
    }

    [Fact]
    public async Task An_invalid_expression_is_reported_with_problems()
    {
        await using var engine = new EngineInMemory();
        var expression = Node("""{ "id": "n-x", "kind": "rule", "rule": "applicant.unknown" }""");

        var evaluation = await engine.Client.EvaluateAsync("loan-application", expression, Element(Context), Ct);

        var problem = Assert.Single(Assert.IsType<EngineExpressionInvalid>(evaluation).Problems);
        Assert.Equal(("rule-unknown", "n-x"), (problem.Code, problem.NodeId));
    }

    [Fact]
    public async Task A_request_over_the_engine_limit_is_too_large()
    {
        await using var engine = new EngineInMemory();
        var context = Element($$"""{ "amount": 1, "padding": "{{new string('a', 300_000)}}" }""");

        await Assert.ThrowsAsync<EngineRequestTooLargeException>(
            () => engine.Client.EvaluateAsync("loan-application", Node(Expression), context, Ct));
    }

    [Theory]
    [InlineData(200, "{}")]
    [InlineData(200, "{\"valid\":false,\"errors\":[]}")]
    [InlineData(400, "{\"type\":\"inline-disabled\"}")]
    [InlineData(403, "{\"type\":\"forbidden\"}")]
    [InlineData(422, "{\"type\":\"expression-invalid\",\"errors\":[]}")]
    [InlineData(500, "not json")]
    [InlineData(503, "[]")]
    public async Task An_unexpected_answer_to_a_post_is_engine_unavailable(int status, string body)
    {
        await using var api = new StudioApi().WithEngine(StubEngine.Answering((HttpStatusCode)status, body));
        var client = api.EngineClient();

        await Assert.ThrowsAsync<EngineUnavailableException>(
            () => client.ValidateAsync(Definition(Node(Expression)), Ct));
        await Assert.ThrowsAsync<EngineUnavailableException>(
            () => client.EvaluateAsync("loan-application", Node(Expression), Element(Context), Ct));
    }

    private static JsonNode Node(string json) => JsonNode.Parse(json)!;

    private static JsonElement Element(string json) => JsonSerializer.Deserialize<JsonElement>(json);

    private static EngineRuleSetDefinition Definition(JsonNode expression) =>
        new("loan", 1, "loan-application", "ShortCircuit", expression);
}
