using System.Net;
using System.Text.Json;

namespace RulesEngine.Api.Tests;

public sealed class EvaluationTests
{
    [Fact]
    public async Task The_spec_example_returns_the_spec_response()
    {
        using var api = new TestApi();

        var response = await api.PostAsync(Requests.Evaluations, Requests.Spec);

        Assert.Equal(HttpStatusCode.OK, response.Status);
        Assert.Equal("application/json", response.ContentType);
        var body = response.Json;
        Assert.Equal(
            ["decision", "ruleSetId", "ruleSetVersion", "evaluationId", "durationMs", "trace"],
            body.EnumerateObject().Select(property => property.Name));
        Assert.True(body.GetProperty("decision").GetBoolean());
        Assert.Equal("loan-eligibility", body.GetProperty("ruleSetId").GetString());
        Assert.Equal(3, body.GetProperty("ruleSetVersion").GetInt32());
        var expectedTrace = JsonElement.Parse(
            """
            [
              { "path": "/",      "node": "and",                      "result": "Satisfied" },
              { "path": "/10",    "node": "applicant.minimum-age",    "result": "Satisfied" },
              { "path": "/20",    "node": "or",                       "result": "Satisfied" },
              { "path": "/20/10", "node": "applicant.country-in",     "result": "NotSatisfied", "reason": "FR is not in [BE, LU, NL]" },
              { "path": "/20/20", "node": "loan.has-guarantor",       "result": "Satisfied" },
              { "path": "/30",    "node": "not",                      "result": "Satisfied" },
              { "path": "/30/10", "node": "applicant.is-blacklisted", "result": "NotSatisfied" }
            ]
            """);
        Assert.True(
            JsonElement.DeepEquals(expectedTrace, body.GetProperty("trace")),
            body.GetProperty("trace").GetRawText());
    }

    [Theory]
    [InlineData("")]
    [InlineData(""", "options": null""")]
    [InlineData(""", "options": { }""")]
    [InlineData(""", "options": { "includeTrace": false }""")]
    public async Task The_trace_is_absent_unless_requested(string options)
    {
        using var api = new TestApi();

        var response = await api.PostAsync(
            Requests.Evaluations,
            $$"""{ "ruleSetId": "loan-eligibility", "context": {{Requests.Context}} {{options}} }""");

        Assert.Equal(HttpStatusCode.OK, response.Status);
        Assert.False(response.Json.TryGetProperty("trace", out _));
        Assert.Equal(3, response.Json.GetProperty("ruleSetVersion").GetInt32());
    }

    [Fact]
    public async Task Each_evaluation_gets_a_new_version_7_id_and_a_duration()
    {
        using var api = new TestApi();

        var first = (await api.PostAsync(Requests.Evaluations, Requests.Spec)).Json;
        var second = (await api.PostAsync(Requests.Evaluations, Requests.Spec)).Json;

        var id = first.GetProperty("evaluationId").GetGuid();
        Assert.Equal(7, id.Version);
        Assert.NotEqual(id, second.GetProperty("evaluationId").GetGuid());
        Assert.True(first.GetProperty("durationMs").GetDouble() >= 0);
    }

    [Fact]
    public async Task An_inline_response_has_no_rule_set_id_or_version()
    {
        using var api = new TestApi();

        var response = await api.PostAsync(Requests.Evaluations, Requests.Inline(Requests.Guarantor));

        Assert.Equal(HttpStatusCode.OK, response.Status);
        Assert.Equal(
            ["decision", "evaluationId", "durationMs"],
            response.Json.EnumerateObject().Select(property => property.Name));
    }

    [Fact]
    public async Task A_content_type_with_a_charset_and_a_byte_order_mark_are_accepted()
    {
        using var api = new TestApi();

        var response = await api.PostAsync(
            Requests.Evaluations, '﻿' + Requests.Spec, "application/json; charset=utf-8");

        Assert.Equal(HttpStatusCode.OK, response.Status);
    }
}
