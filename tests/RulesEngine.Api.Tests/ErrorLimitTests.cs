using System.Net;
using System.Text.Json;
using RulesEngine.Api.Http;

namespace RulesEngine.Api.Tests;

/// <summary>An error response lists at most 100 errors, then one entry saying how many are left out.</summary>
public sealed class ErrorLimitTests
{
    // One bad list item gives one error.
    private static string BadCountries(int count) =>
        $$"""{ "kind": "rule", "rule": "applicant.country-in", "parameters": { "countries": [{{string.Join(",", Enumerable.Repeat("1", count))}}] } }""";

    private static string UnknownFields(int count) =>
        string.Join(",", Enumerable.Range(0, count).Select(i => $"\"x{i}\": 1"));

    [Fact]
    public async Task An_invalid_expression_response_is_capped()
    {
        using var api = new TestApi();

        var response = await api.PostAsync(Requests.Evaluations, Requests.Inline(BadCountries(5000)));

        var errors = response.AssertProblem(HttpStatusCode.UnprocessableEntity, "expression-invalid")
            .GetProperty("errors");
        AssertCapped(errors);
        Assert.True(response.Text.Length < 20_000, $"The response has {response.Text.Length} characters.");
    }

    [Fact]
    public async Task A_validation_response_is_capped_and_still_says_invalid()
    {
        using var api = new TestApi();

        var response = await api.PostAsync(
            "/api/v1/rulesets/validate",
            $$"""{ "id": "x", "version": 1, {{Requests.Schema}}, "expression": {{BadCountries(5000)}} }""");

        Assert.Equal(HttpStatusCode.OK, response.Status);
        Assert.False(response.Json.GetProperty("valid").GetBoolean());
        AssertCapped(response.Json.GetProperty("errors"));
    }

    [Theory]
    [InlineData(100, 100, null)]
    [InlineData(101, 101, "1 more error is not shown")]
    [InlineData(250, 101, "150 more errors are not shown")]
    public async Task An_invalid_request_response_is_capped(int fields, int listed, string? summary)
    {
        using var api = new TestApi();

        var response = await api.PostAsync(
            Requests.Evaluations, $$"""{ "ruleSetId": "a", "context": {}, {{UnknownFields(fields)}} }""");

        var errors = response.AssertProblem(HttpStatusCode.BadRequest, "request-invalid")
            .GetProperty("errors").EnumerateArray().ToList();
        Assert.Equal(listed, errors.Count);
        var last = errors[^1];
        Assert.Equal(summary ?? "is not a known field", last.GetProperty("message").GetString());
        Assert.Equal(summary is null ? "x99" : "", last.GetProperty("location").GetString());
    }

    [Fact]
    public void The_summary_of_context_errors_has_their_shape()
    {
        Application.Contexts.ContextError[] errors =
            [.. Enumerable.Range(0, 102).Select(i => new Application.Contexts.ContextError($"f{i}", "is required", ["a"]))];

        var capped = ErrorLimit.Apply(errors);

        Assert.Equal(101, capped.Count);
        Assert.Equal("", capped[^1].Field);
        Assert.Equal("2 more errors are not shown", capped[^1].Message);
        Assert.Empty(capped[^1].RuleIds);
    }

    private static void AssertCapped(JsonElement errors)
    {
        Assert.Equal(101, errors.GetArrayLength());
        Assert.Matches("^[0-9]+ more errors are not shown$", errors[100].GetProperty("message").GetString());
    }
}
