using System.Net;

namespace RulesEngine.Api.Tests;

public sealed class ValidateTests
{
    private const string Path = "/api/v1/rulesets/validate";

    private const string Valid = """
        { "id": "loan-eligibility", "version": 3, "contextSchema": "loan-application",
          "expression": { "kind": "rule", "rule": "loan.has-guarantor" } }
        """;

    [Fact]
    public async Task A_valid_definition_has_no_errors_even_if_it_matches_a_loaded_one()
    {
        using var api = new TestApi();

        var response = await api.PostAsync(Path, Valid);

        Assert.Equal(HttpStatusCode.OK, response.Status);
        Assert.True(response.Json.GetProperty("valid").GetBoolean());
        Assert.Empty(response.Json.GetProperty("errors").EnumerateArray());
        Assert.Empty(api.Rules.Calls);
    }

    [Theory]
    [InlineData("", "is required")]
    [InlineData("\"contextSchema\": \"no-such-schema\",", "unknown context schema 'no-such-schema'")]
    public async Task A_definition_needs_a_known_context_schema(string member, string message)
    {
        using var api = new TestApi();

        var response = await api.PostAsync(
            Path,
            $$"""
            { "id": "x", "version": 1, {{member}}
              "expression": { "kind": "rule", "rule": "loan.has-guarantor" } }
            """);

        Assert.False(response.Json.GetProperty("valid").GetBoolean());
        var error = Assert.Single(response.Json.GetProperty("errors").EnumerateArray());
        Assert.Equal("contextSchema", error.GetProperty("location").GetString());
        Assert.Equal(message, error.GetProperty("message").GetString());
        Assert.Equal("definition-invalid", error.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Every_error_is_reported_together()
    {
        using var api = new TestApi();

        var response = await api.PostAsync(
            Path,
            """
            { "version": 0, "evaluationMode": "Sometimes", "extra": 1,
              "expression": { "kind": "and", "children": [
                { "kind": "rule", "order": 10, "rule": "no.such-rule" },
                { "kind": "rule", "order": 10, "rule": "applicant.minimum-age", "parameters": { "minimumAge": -1 } },
                { "kind": "nand", "order": 20 },
                { "kind": "not", "order": 30, "children": [] },
                { "kind": "rule", "rule": "loan.has-guarantor" } ] } }
            """);

        Assert.Equal(HttpStatusCode.OK, response.Status);
        Assert.False(response.Json.GetProperty("valid").GetBoolean());
        Assert.Equal(
            [
                "contextSchema",
                "evaluationMode",
                "expression.children[0].rule",
                "expression.children[1].order",
                "expression.children[1].parameters",
                "expression.children[2].kind",
                "expression.children[3].children",
                "expression.children[4].order",
                "extra",
                "id",
                "version",
            ],
            response.Json.GetProperty("errors").EnumerateArray()
                .Select(error => error.GetProperty("location").GetString())
                .Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task The_configured_limits_apply_and_only_the_node_limit_is_reported()
    {
        // The limit applies to loaded files too, so this service needs a folder that fits it.
        using var folder = new TempRuleSets();
        folder.Add("small.json", "small", 1);
        using var api = new TestApi().With("MaxNodes", "2").With("RuleSetsPath", folder.Path);

        var response = await api.PostAsync(
            Path,
            """
            { "id": "x", "version": 1, "contextSchema": "loan-application", "expression": { "kind": "and", "children": [
              { "kind": "nand" }, { "kind": "nand" } ] } }
            """);

        var error = Assert.Single(response.Json.GetProperty("errors").EnumerateArray());
        Assert.Contains("3 nodes", error.GetProperty("message").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Validation_works_when_inline_expressions_are_disabled()
    {
        using var api = new TestApi().With("AllowInlineExpressions", "false");

        var response = await api.PostAsync(Path, Valid);

        Assert.True(response.Json.GetProperty("valid").GetBoolean());
    }

    [Theory]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("{")]
    public async Task A_body_that_is_not_a_json_object_is_an_invalid_request(string body)
    {
        using var api = new TestApi();

        var response = await api.PostAsync(Path, body);

        response.AssertProblem(HttpStatusCode.BadRequest, "request-invalid");
    }

    [Fact]
    public async Task The_size_limit_applies()
    {
        using var api = new TestApi().With("MaxRequestBodyBytes", "10");

        var response = await api.PostAsync(Path, Valid);

        response.AssertProblem(HttpStatusCode.RequestEntityTooLarge, "payload-too-large");
    }

    [Fact]
    public async Task Another_content_type_is_unsupported()
    {
        using var api = new TestApi();

        var response = await api.PostAsync(Path, Valid, "text/plain");

        response.AssertProblem(HttpStatusCode.UnsupportedMediaType, "unsupported-media-type");
    }
}
