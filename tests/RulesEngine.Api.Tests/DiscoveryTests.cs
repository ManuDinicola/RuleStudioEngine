using System.Net;
using System.Text.Json;

namespace RulesEngine.Api.Tests;

public sealed class DiscoveryTests
{
    [Fact]
    public async Task Rules_are_listed_with_their_schemas()
    {
        using var api = new TestApi();

        var response = await api.GetAsync("/api/v1/rules");

        Assert.Equal(HttpStatusCode.OK, response.Status);
        var rules = response.Json.EnumerateArray().ToDictionary(rule => rule.GetProperty("id").GetString()!);
        // New rules need no change here.
        Assert.All(
            ["applicant.country-in", "applicant.is-blacklisted", "applicant.minimum-age", "loan.has-guarantor"],
            id => Assert.Contains(id, rules.Keys));
        var listed = response.Json.EnumerateArray().Select(rule => rule.GetProperty("id").GetString()!).ToList();
        Assert.Equal(listed.Order(StringComparer.Ordinal), listed);
        Assert.All(rules.Values, rule =>
        {
            Assert.Equal(
                ["contextSchema", "deprecated", "description", "displayName", "id", "parameterSchema"],
                rule.EnumerateObject().Select(member => member.Name).Order(StringComparer.Ordinal));
            Assert.NotEmpty(rule.GetProperty("description").GetString()!);
            Assert.NotEmpty(rule.GetProperty("displayName").GetString()!);
            Assert.Equal("object", rule.GetProperty("parameterSchema").GetProperty("type").GetString());
        });

        var countryIn = rules["applicant.country-in"];
        Assert.Equal("Country in list", countryIn.GetProperty("displayName").GetString());
        Assert.Equal("loan-application", countryIn.GetProperty("contextSchema").GetString());
        Assert.False(countryIn.GetProperty("deprecated").GetBoolean());

        var minimumAge = rules["applicant.minimum-age"];
        var parameters = minimumAge.GetProperty("parameterSchema");
        Assert.Equal(["minimumAge"], Required(parameters));
        Assert.False(parameters.GetProperty("additionalProperties").GetBoolean());

        var none = rules["loan.has-guarantor"].GetProperty("parameterSchema");
        Assert.False(none.TryGetProperty("properties", out var properties) && properties.EnumerateObject().Any());
    }

    [Fact]
    public async Task Context_schemas_are_listed_with_their_json_schema()
    {
        using var api = new TestApi();

        var response = await api.GetAsync("/api/v1/context-schemas");

        Assert.Equal(HttpStatusCode.OK, response.Status);
        // New context schemas need no change here.
        var schema = response.Json.EnumerateArray()
            .Single(item => item.GetProperty("id").GetString() == "loan-application");
        Assert.Equal(
            ["id", "jsonSchema", "name"],
            schema.EnumerateObject().Select(member => member.Name).Order(StringComparer.Ordinal));
        Assert.Equal("Loan application", schema.GetProperty("name").GetString());
        Assert.True(
            JsonElement.DeepEquals(
                JsonElement.Parse(
                    """
                    { "type": "object",
                      "properties": {
                        "applicant": { "type": "object",
                          "properties": {
                            "age": { "type": "integer" },
                            "countryCode": { "type": "string" },
                            "isBlacklisted": { "type": "boolean" } },
                          "required": ["age", "countryCode"] },
                        "amount": { "type": "number" },
                        "hasGuarantor": { "type": "boolean" } },
                      "required": ["applicant", "amount"] }
                    """),
                schema.GetProperty("jsonSchema")),
            response.Text);
    }

    [Fact]
    public async Task Rule_sets_are_listed_with_their_versions()
    {
        using var folder = new TempRuleSets();
        folder.Add("b.json", "beta", 1);
        folder.Add("a2.json", "alpha", 2);
        folder.Add("a10.json", "alpha", 10);
        using var api = new TestApi().With("RuleSetsPath", folder.Path);

        var response = await api.GetAsync("/api/v1/rulesets");

        Assert.Equal(HttpStatusCode.OK, response.Status);
        Assert.True(
            JsonElement.DeepEquals(
                JsonElement.Parse(
                    """
                    [ { "id": "alpha", "latestVersion": 10, "versions": [2, 10] },
                      { "id": "beta",  "latestVersion": 1,  "versions": [1] } ]
                    """),
                response.Json),
            response.Text);
    }

    [Theory]
    [InlineData("")]
    [InlineData("?version=3")]
    public async Task A_definition_is_returned_as_written(string query)
    {
        using var api = new TestApi();

        var response = await api.GetAsync("/api/v1/rulesets/loan-eligibility" + query);

        Assert.Equal(HttpStatusCode.OK, response.Status);
        var shipped = await File.ReadAllTextAsync(
            Path.Combine(AppContext.BaseDirectory, "rulesets", "loan-eligibility.v3.json"),
            TestContext.Current.CancellationToken);
        Assert.True(JsonElement.DeepEquals(JsonElement.Parse(shipped), response.Json), response.Text);
    }

    [Theory]
    [InlineData("/api/v1/rulesets/unknown")]
    [InlineData("/api/v1/rulesets/loan-eligibility?version=4")]
    [InlineData("/api/v1/rulesets/LOAN-ELIGIBILITY")]
    public async Task An_unknown_definition_is_not_found(string path)
    {
        using var api = new TestApi();

        var response = await api.GetAsync(path);

        response.AssertProblem(HttpStatusCode.NotFound, "ruleset-not-found");
    }

    [Theory]
    [InlineData("?version=abc")]
    [InlineData("?version=0")]
    [InlineData("?version=")]
    [InlineData("?version=1.5")]
    [InlineData("?version=3&version=4")]
    public async Task A_bad_version_is_an_invalid_request(string query)
    {
        using var api = new TestApi();

        var response = await api.GetAsync("/api/v1/rulesets/loan-eligibility" + query);

        response.AssertProblem(HttpStatusCode.BadRequest, "request-invalid");
    }

    private static string[] Required(JsonElement schema) =>
        [.. schema.GetProperty("required").EnumerateArray().Select(name => name.GetString()!)];
}
