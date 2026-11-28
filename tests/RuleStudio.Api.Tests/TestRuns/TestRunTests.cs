using System.Net;
using System.Text.Json;
using RuleStudio.Api.Tests.Persistence;
using RuleStudio.Domain;
using static RuleStudio.Api.Tests.RuleSets.RuleSetHost;
using static RuleStudio.Api.Tests.Validation.CheckFixtures;

namespace RuleStudio.Api.Tests.TestRuns;

/// <summary>A test run of a canvas graph on the real engine.</summary>
public sealed class TestRunTests(StudioDatabaseServer server)
{
    private static string Line(JsonElement node) =>
        $"{node.GetProperty("nodeId").GetString()}={node.GetProperty("result").GetString()}"
        + (node.TryGetProperty("reason", out var reason) ? $" ({reason.GetString()})" : "");

    // The acceptance criterion of SPEC 2: the context of SPEC 1 section 6.1.
    [Fact]
    public async Task The_example_of_the_specification_is_TRUE_with_two_nodes_not_satisfied()
    {
        await using var host = await HostAsync(server);
        using var viewer = await host.ViewerAsync();
        var audited = (await host.AuditAsync()).Count;

        var answer = await PostOkAsync(viewer, TestRun, TestRunBody(SpecGraph()));

        Assert.True(answer.GetProperty("decision").GetBoolean());
        Assert.True(answer.GetProperty("durationMs").GetDouble() >= 0);
        var nodes = answer.GetProperty("nodes").EnumerateArray().ToList();
        Assert.Equal(
            ["decision", "n-and", "n-adult", "n-or", "n-country", "n-guarantor", "n-not", "n-blacklisted"],
            nodes.Select(node => node.GetProperty("nodeId").GetString()));
        Assert.All(nodes, node => Assert.Equal(
            node.GetProperty("nodeId").GetString() is "n-country" or "n-blacklisted" ? "NotSatisfied" : "Satisfied",
            node.GetProperty("result").GetString()));
        Assert.Contains("n-country=NotSatisfied (FR is not in [BE, LU, NL])", nodes.Select(Line));
        Assert.Equal(audited, (await host.AuditAsync()).Count);
    }

    [Fact]
    public async Task A_false_decision_is_shown_on_the_decision_node()
    {
        await using var host = await HostAsync(server);
        using var viewer = await host.ViewerAsync();
        var context = SpecContext.Replace(
            "\"hasGuarantor\": true", "\"hasGuarantor\": false", StringComparison.Ordinal);

        var answer = await PostOkAsync(viewer, TestRun, TestRunBody(SpecGraph(), context));

        Assert.False(answer.GetProperty("decision").GetBoolean());
        Assert.Equal("decision=NotSatisfied", Line(answer.GetProperty("nodes")[0]));
    }

    [Fact]
    public async Task A_rule_that_fails_gives_no_decision_and_marks_its_node()
    {
        await using var host = await HostAsync(server, failingRule: "applicant.country-in");
        using var viewer = await host.ViewerAsync();

        var answer = await PostOkAsync(viewer, TestRun, TestRunBody(SpecGraph()));

        Assert.Equal(JsonValueKind.Null, answer.GetProperty("decision").ValueKind);
        Assert.Equal(JsonValueKind.Null, answer.GetProperty("durationMs").ValueKind);
        Assert.Equal("n-country=Error", Line(Assert.Single(answer.GetProperty("nodes").EnumerateArray())));
    }

    [Fact]
    public async Task A_stray_node_does_not_stop_a_test_run()
    {
        await using var host = await HostAsync(server);
        using var viewer = await host.ViewerAsync();
        var graph = SpecGraph();
        graph = graph with
        {
            Nodes = [.. graph.Nodes, new("n-stray", GraphNodeTypes.Gate, new(0, 0), GateOperators.And, null, null, null)],
        };

        var answer = await PostOkAsync(viewer, TestRun, TestRunBody(graph));

        Assert.Equal(8, answer.GetProperty("nodes").GetArrayLength());
    }

    [Theory]
    [InlineData("empty", "decision-no-input")]
    [InlineData("rule", "rule-unknown")]
    [InlineData("condition", "condition-unknown")]
    public async Task A_graph_with_errors_cannot_be_run(string kind, string code)
    {
        await using var host = await HostAsync(server);
        using var viewer = await host.ViewerAsync();
        var graph = kind switch
        {
            "empty" => CanvasGraph.Empty("loan-application"),
            "rule" => Single("loan.no-such-rule"),
            _ => Single() with
            {
                Nodes =
                [
                    Single().Nodes[0],
                    new("n-1", GraphNodeTypes.Condition, new(0, 0), null, new("applicant.is-adult", 9), null, null),
                ],
            },
        };

        using var response = await SendAsync(viewer, HttpMethod.Post, TestRun, TestRunBody(graph));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var body = await response.ReadJsonAsync();
        Assert.Equal("graph-invalid", body.GetProperty("type").GetString());
        Assert.Equal(code, body.GetProperty("problems")[0].GetProperty("code").GetString());
    }

    [Theory]
    [InlineData("""{ "applicant": { "age": "old" } }""")]
    [InlineData("""{ "applicant": { "age": 1e200000, "countryCode": "BE" }, "amount": 1 }""")]
    [InlineData("null")]
    [InlineData("[]")]
    public async Task A_context_that_does_not_fit_is_context_invalid(string context)
    {
        await using var host = await HostAsync(server);
        using var viewer = await host.ViewerAsync();

        using var response = await SendAsync(viewer, HttpMethod.Post, TestRun, TestRunBody(SpecGraph(), context));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.ReadJsonAsync();
        Assert.Equal("context-invalid", body.GetProperty("type").GetString());
        Assert.NotEqual(0, body.GetProperty("errors").GetArrayLength());
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{ "context": {} }""")]
    [InlineData("""{ "graph": null, "context": {} }""")]
    [InlineData("""{ "graph": {}, "context": {} }""")]
    [InlineData("""{ "context": { "a": "\u0000" } }""")]
    [InlineData("""{ "context": { "\udc00": 1 } }""")]
    [InlineData("{ nope")]
    public async Task A_hostile_body_is_400(string body)
    {
        await using var host = await HostAsync(server);
        using var viewer = await host.ViewerAsync();

        using var response = await SendAsync(viewer, HttpMethod.Post, TestRun, body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("request-invalid", await response.ReadProblemTypeAsync());
    }
}
