using System.Net;
using Microsoft.Extensions.Logging;

namespace RulesEngine.Api.Tests;

/// <summary>An unpaired surrogate escape cannot be decoded. It is bad input, never a server error.</summary>
public sealed class HostileStringTests
{
    [Theory]
    [InlineData("""{ "kind": "\uD800" }""")]
    [InlineData("""{ "kind": "rule", "rule": "\uD800" }""")]
    [InlineData("""{ "kind": "and", "children": [ { "kind": "rule", "order": 1, "rule": "\uDC00" }, { "kind": "\uD800", "order": 2 } ] }""")]
    [InlineData("""{ "kind": "rule", "rule": "applicant.country-in", "parameters": { "countries": ["\uD800"] } }""")]
    public async Task In_an_inline_expression_it_is_an_invalid_expression(string expression)
    {
        using var api = new TestApi();

        var response = await api.PostAsync(Requests.Evaluations, Requests.Inline(expression));

        response.AssertProblem(HttpStatusCode.UnprocessableEntity, "expression-invalid");
        Assert.DoesNotContain(api.Logs.Entries, entry => entry.Level >= LogLevel.Error);
    }

    [Fact]
    public async Task In_the_context_it_is_an_invalid_context()
    {
        using var api = new TestApi();

        var response = await api.PostAsync(
            Requests.Evaluations,
            Requests.ForRuleSet("""{ "applicant": { "age": 30, "countryCode": "\uD800" }, "amount": 1 }"""));

        response.AssertProblem(HttpStatusCode.BadRequest, "context-invalid");
        Assert.DoesNotContain(api.Logs.Entries, entry => entry.Level >= LogLevel.Error);
    }
}
