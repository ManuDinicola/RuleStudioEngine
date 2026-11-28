using System.Net;
using System.Text.Json;

namespace RulesEngine.Api.Tests;

/// <summary>No-code conditions as clients see them.</summary>
public sealed class ConditionTests
{
    private const string Validate = "/api/v1/rulesets/validate";

    // A code rule and two conditions side by side, as Studio sends them.
    private const string Mixed = """
        { "kind": "and", "id": "n-root", "children": [
          { "kind": "rule", "id": "n-country", "order": 10, "rule": "applicant.country-in",
            "parameters": { "countries": ["BE", "LU", "NL"] } },
          { "kind": "condition", "id": "n-adult", "order": 20, "condition": {
            "id": "applicant.is-adult", "version": 2, "match": "all",
            "clauses": [ { "field": "applicant.age", "operator": "gte", "value": 18 } ] } },
          { "kind": "condition", "id": "n-safe", "order": 30, "condition": {
            "id": "loan.is-safe", "version": 1, "match": "any",
            "clauses": [
              { "field": "amount", "operator": "lt", "value": 10000 },
              { "field": "hasGuarantor", "operator": "isTrue" },
              { "field": "applicant.countryCode", "operator": "in", "value": ["be", "lu"] } ] } } ] }
        """;

    [Fact]
    public async Task A_mixed_expression_returns_every_node_with_its_id_result_and_reason_in_full_mode()
    {
        using var api = new TestApi();

        var response = await api.PostAsync(
            Requests.Evaluations,
            $$"""
            { {{Requests.Schema}}, "expression": {{Mixed}},
              "context": { "applicant": { "age": 16, "countryCode": "BE" }, "amount": 25000 },
              "options": { "evaluationMode": "Full", "includeTrace": true } }
            """);

        Assert.True(response.Status == HttpStatusCode.OK, response.Text);
        Assert.False(response.Json.GetProperty("decision").GetBoolean());
        var trace = response.Json.GetProperty("trace").EnumerateArray().ToList();
        Assert.Equal(
            [
                ("/", "and", "n-root", "NotSatisfied", null),
                ("/10", "applicant.country-in", "n-country", "Satisfied", null),
                ("/20", "applicant.is-adult@2", "n-adult", "NotSatisfied", "applicant.age = 16, expected >= 18"),
                (
                    "/30",
                    "loan.is-safe@1",
                    "n-safe",
                    "Satisfied",
                    "amount = 25000, expected < 10000; hasGuarantor is absent, expected true; "
                        + "applicant.countryCode = \"BE\", expected in [\"be\", \"lu\"]"),
            ],
            trace.Select(entry => (
                entry.GetProperty("path").GetString(),
                entry.GetProperty("node").GetString(),
                entry.GetProperty("nodeId").GetString(),
                entry.GetProperty("result").GetString(),
                entry.TryGetProperty("reason", out var reason) ? reason.GetString() : null)));
    }

    [Fact]
    public async Task A_condition_is_skipped_in_short_circuit_mode()
    {
        using var api = new TestApi();

        var response = await api.PostAsync(
            Requests.Evaluations,
            $$"""
            { {{Requests.Schema}}, "expression": {{Mixed}},
              "context": { "applicant": { "age": 16, "countryCode": "FR" }, "amount": 25000 },
              "options": { "includeTrace": true } }
            """);

        Assert.True(response.Status == HttpStatusCode.OK, response.Text);
        var trace = response.Json.GetProperty("trace").EnumerateArray().ToList();
        Assert.Equal(
            ["NotSatisfied", "NotSatisfied", "Skipped", "Skipped"],
            trace.Select(entry => entry.GetProperty("result").GetString()));
        Assert.Equal("loan.is-safe@1", trace[3].GetProperty("node").GetString());
    }

    [Fact]
    public async Task A_rule_set_file_with_a_condition_is_loaded_and_evaluated()
    {
        using var folder = new TempRuleSets();
        File.WriteAllText(
            Path.Combine(folder.Path, "adult.json"),
            $$"""
            { "id": "adult", "version": 1, {{Requests.Schema}}, "expression":
              { "kind": "condition", "condition": { "id": "applicant.is-adult", "version": 1, "match": "all",
                "clauses": [ { "field": "applicant.age", "operator": "gte", "value": 18 } ] } } }
            """);
        using var api = new TestApi().With("RuleSetsPath", folder.Path);

        var response = await api.PostAsync(
            Requests.Evaluations,
            """{ "ruleSetId": "adult", "context": { "applicant": { "age": 18, "countryCode": "BE" }, "amount": 1 } }""");

        Assert.True(response.Status == HttpStatusCode.OK, response.Text);
        Assert.True(response.Json.GetProperty("decision").GetBoolean());
    }

    [Theory]
    [InlineData("""{ "field": "applicant.name", "operator": "eq", "value": "x" }""", "condition-field-unknown", "field")]
    [InlineData("""{ "field": "applicant.age", "operator": "startsWith", "value": "1" }""", "condition-operator-invalid", "operator")]
    [InlineData("""{ "field": "applicant.age", "operator": "isNull" }""", "condition-operator-invalid", "operator")]
    [InlineData("""{ "field": "applicant.age", "operator": "between", "value": [65, 18] }""", "condition-value-invalid", "value")]
    [InlineData("""{ "field": "amount", "operator": "eq", "value": 1e400 }""", "condition-value-invalid", "value")]
    public async Task Both_validation_and_evaluation_report_the_condition_codes(string clause, string code, string member)
    {
        var expression = $$"""
            { "kind": "condition", "id": "n", "condition": {
              "id": "c", "version": 1, "match": "all", "clauses": [ {{clause}} ] } }
            """;
        using var api = new TestApi();

        var validation = await api.PostAsync(
            Validate, $$"""{ "id": "x", "version": 1, {{Requests.Schema}}, "expression": {{expression}} }""");
        var evaluation = await api.PostAsync(Requests.Evaluations, Requests.Inline(expression));

        AssertError(validation.Json.GetProperty("errors"), code, $"expression.condition.clauses[0].{member}");
        AssertError(
            evaluation.AssertProblem(HttpStatusCode.UnprocessableEntity, "expression-invalid").GetProperty("errors"),
            code,
            $"expression.condition.clauses[0].{member}");
    }

    [Fact]
    public async Task An_unknown_schema_is_reported_and_the_condition_is_not_evaluated()
    {
        using var api = new TestApi();

        var response = await api.PostAsync(
            Requests.Evaluations,
            """
            { "contextSchema": "nope", "context": {}, "expression": { "kind": "condition", "condition": {
              "id": "c", "version": 1, "match": "all",
              "clauses": [ { "field": "applicant.age", "operator": "gte", "value": 18 } ] } } }
            """);

        var error = Assert.Single(response.AssertProblem(HttpStatusCode.UnprocessableEntity, "expression-invalid")
            .GetProperty("errors").EnumerateArray());
        Assert.Equal("contextSchema", error.GetProperty("location").GetString());
    }

    [Fact]
    public async Task Condition_reasons_and_context_values_are_never_logged()
    {
        using var api = new TestApi();

        var response = await api.PostAsync(
            Requests.Evaluations,
            $$"""
            { {{Requests.Schema}}, "expression": {{Mixed}},
              "context": { "applicant": { "age": 16, "countryCode": "SECRETLAND" }, "amount": 987654321 },
              "options": { "evaluationMode": "Full", "includeTrace": true } }
            """);

        Assert.Contains("SECRETLAND", response.Text, StringComparison.Ordinal);
        Assert.NotEmpty(api.Logs.Entries);
        Assert.All(api.Logs.Entries, entry =>
        {
            Assert.DoesNotContain("SECRETLAND", entry.Message, StringComparison.Ordinal);
            Assert.DoesNotContain("987654321", entry.Message, StringComparison.Ordinal);
            Assert.DoesNotContain("expected", entry.Message, StringComparison.Ordinal);
        });
    }

    [Fact]
    public async Task The_openapi_document_describes_condition_nodes()
    {
        using var api = new TestApi();

        var document = (await api.GetAsync("/openapi/v1.json")).Json;

        var schemas = document.GetProperty("components").GetProperty("schemas");
        foreach (var path in new[] { Requests.Evaluations, Validate })
        {
            var body = document.GetProperty("paths").GetProperty(path).GetProperty("post").GetProperty("requestBody")
                .GetProperty("content").GetProperty("application/json").GetProperty("schema");
            if (body.TryGetProperty("$ref", out var reference))
            {
                body = schemas.GetProperty(reference.GetString()!.Split('/')[^1]);
            }

            var description = body.GetProperty("properties").GetProperty("expression").GetProperty("description")
                .GetString();
            Assert.Contains("'condition'", description, StringComparison.Ordinal);
        }
    }

    private static void AssertError(JsonElement errors, string code, string location)
    {
        var error = Assert.Single(errors.EnumerateArray());
        Assert.Equal(code, error.GetProperty("code").GetString());
        Assert.Equal(location, error.GetProperty("location").GetString());
        Assert.Equal("n", error.GetProperty("nodeId").GetString());
    }
}
