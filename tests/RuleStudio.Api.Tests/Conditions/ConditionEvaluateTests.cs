using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using RuleStudio.Api.Tests.Persistence;
using static RuleStudio.Api.Tests.Conditions.ConditionHost;
using static RuleStudio.Api.Tests.RuleSets.RuleSetHost;

namespace RuleStudio.Api.Tests.Conditions;

/// <summary>The quick test, against the real engine. It works for a condition that is not saved yet.</summary>
public sealed class ConditionEvaluateTests(StudioDatabaseServer server)
{
    private const string Evaluate = $"{One}/evaluate";
    private const string Secret = "Zq7SecretMarker";

    private static string Body(string context, string? clauses = null, string schema = "loan-application") =>
        $$"""
        { "contextSchema": "{{schema}}", "match": "all", "clauses": {{clauses ?? Clauses()}},
          "context": {{context}} }
        """;

    private static string Context(string age, string country = "BE") =>
        $$"""{ "applicant": { "age": {{age}}, "countryCode": "{{country}}" }, "amount": 1 }""";

    [Theory]
    [InlineData("34", true, "applicant.age = 34, expected >= 18")]
    [InlineData("16", false, "applicant.age = 16, expected >= 18")]
    public async Task It_answers_the_result_and_the_reason_and_saves_nothing(string age, bool result, string reason)
    {
        await using var host = await ConditionHost.CreateAsync(server);
        using var viewer = await host.ViewerAsync();

        using var response = await SendAsync(viewer, HttpMethod.Post, Evaluate, Body(Context(age)));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var answer = await response.ReadJsonAsync();
        Assert.Equal(result, answer.GetProperty("result").GetBoolean());
        Assert.Equal(reason, answer.GetProperty("reason").GetString());
        Assert.Empty(await host.AuditAsync());
    }

    [Theory]
    [InlineData("""{ "applicant": { "age": "old" } }""")]
    [InlineData("""{ "applicant": { "age": 1e200000, "countryCode": "BE" }, "amount": 1 }""")]
    [InlineData("null")]
    [InlineData("[]")]
    public async Task A_context_that_does_not_fit_is_context_invalid(string context)
    {
        await using var host = await ConditionHost.CreateAsync(server);
        using var viewer = await host.ViewerAsync();

        using var response = await SendAsync(viewer, HttpMethod.Post, Evaluate, Body(context));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.ReadJsonAsync();
        Assert.Equal("context-invalid", body.GetProperty("type").GetString());
        Assert.NotEqual(0, body.GetProperty("errors").GetArrayLength());
    }

    [Fact]
    public async Task A_definition_the_engine_rejects_gives_its_problems()
    {
        await using var host = await ConditionHost.CreateAsync(server);
        using var viewer = await host.ViewerAsync();
        var clauses = """[{ "field": "applicant.age", "operator": "gte", "value": "abc" }]""";

        using var response = await SendAsync(viewer, HttpMethod.Post, Evaluate, Body(Context("34"), clauses));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var body = await response.ReadJsonAsync();
        Assert.Equal("graph-invalid", body.GetProperty("type").GetString());
        var problem = body.GetProperty("problems")[0];
        Assert.Equal("condition-value-invalid", problem.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Neither_the_context_nor_the_reason_is_logged()
    {
        var logs = new CapturingLoggerProvider();
        await using var host = await ConditionHost.CreateAsync(server, services => services.AddLogging(logging =>
        {
            logging.AddProvider(logs);
            logging.AddFilter<CapturingLoggerProvider>(null, LogLevel.Trace);
        }));
        using var viewer = await host.ViewerAsync();
        var clauses = """[{ "field": "applicant.countryCode", "operator": "eq", "value": "BE" }]""";

        using var answered = await SendAsync(
            viewer, HttpMethod.Post, Evaluate, Body(Context("34", Secret), clauses));
        using var invalid = await SendAsync(
            viewer, HttpMethod.Post, Evaluate, Body(Context($"\"{Secret}\""), clauses));
        using var unreadable = await SendAsync(
            viewer, HttpMethod.Post, Evaluate, Body($$"""{ "a": "{{Secret}}", }""", clauses));
        using var badText = await SendAsync(
            viewer, HttpMethod.Post, Evaluate, Body($$"""{ "a": "{{Secret}}\u0000" }""", clauses));

        Assert.Contains(Secret, (await answered.ReadJsonAsync()).GetProperty("reason").GetString()!);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, unreadable.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, badText.StatusCode);
        Assert.NotEmpty(logs.Entries);
        Assert.DoesNotContain(logs.Entries, entry => entry.Contains(Secret, StringComparison.Ordinal));
    }
}
