using System.Net;
using System.Text.Json;
using RuleStudio.Api.Tests.Persistence;
using RuleStudio.Domain;
using static RuleStudio.Api.Tests.RuleSets.RuleSetHost;
using static RuleStudio.Api.Tests.Validation.CheckFixtures;

namespace RuleStudio.Api.Tests.TestCases;

/// <summary>Run all, on the real engine.</summary>
public sealed class TestCaseRunTests(StudioDatabaseServer server)
{
    private static readonly string NoGuarantor =
        SpecContext.Replace("\"hasGuarantor\": true", "\"hasGuarantor\": false", StringComparison.Ordinal);

    private static string Line(JsonElement result)
    {
        var text = $"{result.GetProperty("name").GetString()}: expected {result.GetProperty("expected").GetRawText()}";
        if (result.TryGetProperty("actual", out var actual))
        {
            text += $", actual {actual.GetRawText()}";
        }

        return text + $", passed {result.GetProperty("passed").GetRawText()}"
            + (result.TryGetProperty("error", out _) ? ", error" : "");
    }

    [Fact]
    public async Task It_runs_every_case_against_the_draft()
    {
        await using var host = await HostAsync(server);
        using var editor = await host.EditorAsync();
        var first = await CreateCaseAsync(editor, "a right");
        await CreateCaseAsync(editor, "b wrong", NoGuarantor);
        await CreateCaseAsync(editor, "c invalid", """{ "amount": "much" }""");
        using var viewer = await host.ViewerAsync();

        var answer = await PostOkAsync(viewer, Run);

        Assert.Equal(1, answer.GetProperty("passed").GetInt32());
        Assert.Equal(2, answer.GetProperty("failed").GetInt32());
        var results = answer.GetProperty("results");
        Assert.Equal(first, results[0].GetProperty("caseId").GetString());
        Assert.Equal(
            [
                "a right: expected true, actual true, passed true",
                "b wrong: expected true, actual false, passed false",
                "c invalid: expected true, passed false, error",
            ],
            results.EnumerateArray().Select(Line));
    }

    [Fact]
    public async Task A_rule_that_fails_is_the_error_of_the_case()
    {
        await using var host = await HostAsync(server, failingRule: "applicant.country-in");
        using var editor = await host.EditorAsync();
        await CreateCaseAsync(editor, "one");

        var result = (await PostOkAsync(editor, Run)).GetProperty("results")[0];

        Assert.Equal("The rule 'applicant.country-in' failed.", result.GetProperty("error").GetString());
        Assert.False(result.TryGetProperty("actual", out _));
    }

    [Fact]
    public async Task It_runs_against_a_version_when_asked()
    {
        await using var host = await HostAsync(server);
        using var editor = await host.EditorAsync();
        await CreateCaseAsync(editor, "no guarantor", NoGuarantor, expected: false);

        // The stored expression of the version asks for a guarantor only.
        await host.AddVersionAsync(Set, 1, SpecGraph(), RuleSetVersionStatus.Retired);

        var version = await PostOkAsync(editor, $"{Run}?version=1");

        Assert.Equal(1, version.GetProperty("passed").GetInt32());
        Assert.Equal(0, version.GetProperty("failed").GetInt32());
    }

    [Fact]
    public async Task Without_a_draft_it_runs_the_graph_of_the_active_version()
    {
        await using var host = await HostAsync(server);
        using var editor = await host.EditorAsync();
        await host.AddRuleSetAsync("fresh", null);
        await host.AddVersionAsync("fresh", 1, Single());
        using var created = await SendAsync(editor, HttpMethod.Post, "/api/v1/rule-sets/fresh/test-cases", Case("one"));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        var answer = await PostOkAsync(editor, "/api/v1/rule-sets/fresh/test-cases/run");

        Assert.Equal(1, answer.GetProperty("passed").GetInt32());
    }

    [Theory]
    [InlineData("?version=7", HttpStatusCode.NotFound)]
    [InlineData("?version=0", HttpStatusCode.NotFound)]
    [InlineData("?version=one", HttpStatusCode.BadRequest)]
    public async Task An_unknown_version_is_refused(string query, HttpStatusCode status)
    {
        await using var host = await HostAsync(server);
        using var viewer = await host.ViewerAsync();

        using var response = await SendAsync(viewer, HttpMethod.Post, Run + query);

        Assert.Equal(status, response.StatusCode);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_draft_with_errors_cannot_be_run(bool structural)
    {
        await using var host = await HostAsync(
            server, structural ? CanvasGraph.Empty("loan-application") : Single("loan.no-such-rule"));
        using var editor = await host.EditorAsync();
        await CreateCaseAsync(editor, "one");

        using var response = await SendAsync(editor, HttpMethod.Post, Run);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var body = await response.ReadJsonAsync();
        Assert.Equal("graph-invalid", body.GetProperty("type").GetString());
        Assert.NotEqual(0, body.GetProperty("problems").GetArrayLength());
    }

    [Fact]
    public async Task Without_cases_nothing_fails()
    {
        await using var host = await HostAsync(server);
        using var viewer = await host.ViewerAsync();

        var answer = await PostOkAsync(viewer, Run);

        Assert.Equal("""{"passed":0,"failed":0,"results":[]}""", answer.GetRawText());
    }

    [Fact]
    public async Task A_context_too_large_for_the_engine_fails_that_case_only()
    {
        await using var host = await HostAsync(server);
        using var editor = await host.EditorAsync();
        await CreateCaseAsync(editor, "a large", $$"""{ "note": "{{new string('a', 300_000)}}" }""");
        await CreateCaseAsync(editor, "b fine");

        var answer = await PostOkAsync(editor, Run);

        Assert.Equal(1, answer.GetProperty("passed").GetInt32());
        Assert.Equal(1, answer.GetProperty("failed").GetInt32());
        Assert.Contains("too large", answer.GetProperty("results")[0].GetProperty("error").GetString()!);
    }
}
