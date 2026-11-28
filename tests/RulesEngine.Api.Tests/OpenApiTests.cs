using System.Net;
using System.Text.Json;

namespace RulesEngine.Api.Tests;

public sealed class OpenApiTests
{
    [Fact]
    public async Task The_document_describes_every_endpoint_and_both_request_bodies()
    {
        using var api = new TestApi();

        var response = await api.GetAsync("/openapi/v1.json");

        Assert.Equal(HttpStatusCode.OK, response.Status);
        var paths = response.Json.GetProperty("paths");
        Assert.Equal(
            [
                "/api/v1/context-schemas",
                "/api/v1/evaluations",
                "/api/v1/rules",
                "/api/v1/rulesets",
                "/api/v1/rulesets/validate",
                "/api/v1/rulesets/{id}",
            ],
            paths.EnumerateObject().Select(path => path.Name).Order(StringComparer.Ordinal));
        AssertBodyHas(
            paths, "/api/v1/evaluations",
            "ruleSetId", "ruleSetVersion", "expression", "contextSchema", "context", "options");
        AssertBodyHas(
            paths, "/api/v1/rulesets/validate",
            "id", "version", "description", "evaluationMode", "contextSchema", "expression");

        var responses = paths.GetProperty("/api/v1/evaluations").GetProperty("post").GetProperty("responses");
        Assert.Equal(
            ["200", "400", "401", "403", "404", "413", "415", "422", "500", "503"],
            responses.EnumerateObject().Select(status => status.Name).Order(StringComparer.Ordinal));
        var definition = paths.GetProperty("/api/v1/rulesets/{id}").GetProperty("get");
        Assert.Equal(
            ["200", "400", "404", "503"],
            definition.GetProperty("responses").EnumerateObject()
                .Select(status => status.Name)
                .Order(StringComparer.Ordinal));
        var parameters = definition.GetProperty("parameters");
        Assert.Contains(
            parameters.EnumerateArray(), parameter => parameter.GetProperty("name").GetString() == "version");
    }

    private static void AssertBodyHas(JsonElement paths, string path, params string[] expected)
    {
        var schema = paths.GetProperty(path).GetProperty("post").GetProperty("requestBody")
            .GetProperty("content").GetProperty("application/json").GetProperty("schema");

        Assert.Equal(
            expected.Order(StringComparer.Ordinal),
            schema.GetProperty("properties").EnumerateObject()
                .Select(property => property.Name)
                .Order(StringComparer.Ordinal));
    }
}
