using System.Net;
using RuleStudio.Api.Tests.Persistence;
using static RuleStudio.Api.Tests.Conditions.ConditionHost;
using static RuleStudio.Api.Tests.RuleSets.RuleSetHost;

namespace RuleStudio.Api.Tests.Conditions;

/// <summary>Input that cannot be used, or stored, is 400 and never 500.</summary>
public sealed class ConditionInputTests(StudioDatabaseServer server)
{
    private static readonly string[] Targets =
        [ConditionHost.Conditions, $"{ConditionHost.Conditions}/other/versions", $"{One}/evaluate"];

    // The cases are named, because theory data with a lone surrogate does not survive serialisation.
    [Theory]
    [InlineData("huge-number")]
    [InlineData("long-number")]
    [InlineData("tiny-number")]
    [InlineData("nul-value")]
    [InlineData("surrogate-value")]
    [InlineData("surrogate-member")]
    [InlineData("duplicate-member")]
    [InlineData("deep-clauses")]
    [InlineData("very-deep")]
    [InlineData("no-clauses")]
    [InlineData("clauses-object")]
    [InlineData("no-match")]
    [InlineData("truncated")]
    [InlineData("null")]
    [InlineData("array")]
    [InlineData("nul-name")]
    public async Task A_hostile_definition_is_a_bad_request(string name)
    {
        await using var host = await ConditionHost.CreateAsync(server);
        using var editor = await host.EditorAsync();
        await CreateConditionAsync(editor, "other");

        foreach (var target in Targets)
        {
            // The quick test reads no name, and its context is not stored, so numbers there are the engine's matter.
            if (name == "nul-name" && target.EndsWith("evaluate", StringComparison.Ordinal))
            {
                continue;
            }

            using var response = await SendAsync(editor, HttpMethod.Post, target, Hostile(name));

            Assert.True(response.StatusCode == HttpStatusCode.BadRequest, $"{target}: {response.StatusCode}");
            Assert.Equal("request-invalid", await response.ReadProblemTypeAsync());
        }

        Assert.Single(await host.AuditAsync());
    }

    [Theory]
    [InlineData("id", "Not A Slug")]
    [InlineData("id", "long")]
    [InlineData("name", " ")]
    [InlineData("name", "long")]
    [InlineData("description", "long")]
    [InlineData("contextSchema", "no-such-schema")]
    public async Task A_field_out_of_bounds_is_a_bad_request(string field, string value)
    {
        await using var host = await ConditionHost.CreateAsync(server);
        using var editor = await host.EditorAsync();
        var text = value == "long" ? new string('a', 2001) : value;
        var body = field switch
        {
            "id" => NewCondition(id: text),
            "name" => NewCondition(name: text),
            "contextSchema" => NewCondition(schema: text),
            _ => NewCondition().Replace("Legal age", text, StringComparison.Ordinal),
        };

        using var response = await SendAsync(editor, HttpMethod.Post, ConditionHost.Conditions, body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(await host.AuditAsync());
    }

    [Fact]
    public async Task A_comment_that_is_too_long_is_a_bad_request()
    {
        await using var host = await ConditionHost.CreateAsync(server);
        using var editor = await host.EditorAsync();
        await CreateConditionAsync(editor);

        using var response = await SendAsync(
            editor, HttpMethod.Post, $"{One}/versions", NewVersion(comment: new string('a', 2001)));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_quick_test_of_an_unknown_context_schema_is_a_bad_request()
    {
        await using var host = await ConditionHost.CreateAsync(server);
        using var editor = await host.EditorAsync();

        using var response = await SendAsync(
            editor,
            HttpMethod.Post,
            $"{One}/evaluate",
            """{ "contextSchema": "nope", "match": "all", "clauses": [], "context": {} }""");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("request-invalid", await response.ReadProblemTypeAsync());
    }

    [Fact]
    public async Task A_body_over_the_limit_is_too_large()
    {
        await using var host = await ConditionHost.CreateAsync(server);
        using var editor = await host.EditorAsync();

        foreach (var target in new[] { ConditionHost.Conditions, $"{One}/versions", $"{One}/evaluate" })
        {
            using var response = await SendAsync(
                editor, HttpMethod.Post, target, NewCondition(name: new string('a', 1_100_000)));

            Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        }
    }

    [Theory]
    [InlineData("?contextSchema=a%00")]
    public async Task A_filter_that_cannot_be_stored_is_a_bad_request(string query)
    {
        await using var host = await ConditionHost.CreateAsync(server);
        using var viewer = await host.ViewerAsync();

        using var response = await viewer.GetPathAsync(ConditionHost.Conditions + query);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // One body that fits all three requests, so each case differs from a good one in one thing.
    private static string Hostile(string name)
    {
        var clauses = name switch
        {
            "huge-number" => Value("1e200000"),
            "long-number" => Value(new string('9', 200_000)),
            "tiny-number" => Value("[1e-200000, 2]"),
            "nul-value" => Value(@"""a\u0000"""),
            "surrogate-value" => Value(@"""\ud800"""),
            "surrogate-member" => """[{ "\udc00": 1 }]""",
            "duplicate-member" => """[{ "field": "applicant.age", "field": "amount" }]""",
            "deep-clauses" => Value(new string('[', 31) + new string(']', 31)),
            "very-deep" => Value(new string('[', 5000) + new string(']', 5000)),
            "clauses-object" => "{}",
            _ => Clauses(),
        };
        var body = $$"""
            { "id": "applicant.is-adult", "name": "n", "contextSchema": "loan-application", "match": "all",
              "clauses": {{clauses}}, "context": {} }
            """;
        return name switch
        {
            "no-clauses" => body.Replace("\"clauses\"", "\"other\"", StringComparison.Ordinal),
            "no-match" => body.Replace("\"match\"", "\"other\"", StringComparison.Ordinal),
            "truncated" => "{",
            "null" => "null",
            "array" => "[]",
            "nul-name" => body.Replace("\"n\"", @"""n\u0000""", StringComparison.Ordinal),
            _ => body,
        };
    }

    private static string Value(string value) =>
        $$"""[{ "field": "applicant.age", "operator": "gte", "value": {{value}} }]""";
}
