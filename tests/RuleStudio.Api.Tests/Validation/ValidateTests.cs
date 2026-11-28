using System.Diagnostics.Metrics;
using System.Net;
using Microsoft.Extensions.DependencyInjection;
using RuleStudio.Api.Auth;
using RuleStudio.Api.Tests.Engine;
using RuleStudio.Api.Tests.Persistence;
using RuleStudio.Application.Validation;
using RuleStudio.Domain;
using static RuleStudio.Api.Tests.RuleSets.RuleSetHost;
using static RuleStudio.Api.Tests.Validation.CheckFixtures;

namespace RuleStudio.Api.Tests.Validation;

/// <summary>Structural checks, the real engine's checks and Studio's warnings together.</summary>
public sealed class ValidateTests(StudioDatabaseServer server)
{
    private static GraphNode Rule(string id, string rule, string? parameters = null) => new(
        id, GraphNodeTypes.CodeRule, new(0, 0), null, null, rule,
        parameters is null ? null : Entities.Json(parameters));

    private static GraphNode Condition(string id, int version) =>
        new(id, GraphNodeTypes.Condition, new(0, 0), null, new("applicant.is-adult", version), null, null);

    private static CanvasGraph With(CanvasGraph graph, params GraphNode[] more) =>
        graph with { Nodes = [.. graph.Nodes, .. more] };

    private static CanvasGraph OnlyCondition(int version) =>
        Single() with { Nodes = [Single().Nodes[0], Condition("n-1", version)] };

    [Fact]
    public async Task A_good_graph_without_test_cases_only_warns_about_them()
    {
        await using var host = await HostAsync(server);
        using var viewer = await host.ViewerAsync();

        var answer = await PostOkAsync(viewer, Validate, Entities.Text(SpecGraph()));

        Assert.Equal(["no-test-cases/warning/"], Summaries(answer));
        Assert.Contains("/api/v1/rulesets/validate", host.EngineRequests);
    }

    [Fact]
    public async Task With_a_test_case_a_good_graph_has_no_problem()
    {
        await using var host = await HostAsync(server);
        using var editor = await host.EditorAsync();
        await CreateCaseAsync(editor, "French applicant");

        var answer = await PostOkAsync(editor, Validate, Entities.Text(SpecGraph()));

        Assert.Empty(Summaries(answer));
    }

    [Fact]
    public async Task The_engine_reports_rule_problems_of_a_complete_graph()
    {
        await using var host = await HostAsync(server);
        using var viewer = await host.ViewerAsync();

        var answer = await PostOkAsync(viewer, Validate, Entities.Text(Single("loan.no-such-rule")));

        Assert.Contains("rule-unknown/error/n-1", Summaries(answer));
    }

    [Fact]
    public async Task A_problem_of_a_node_in_the_connected_tree_does_not_name_its_place_in_the_expression()
    {
        await using var host = await HostAsync(server);
        using var viewer = await host.ViewerAsync();
        var graph = SpecGraph();
        graph = graph with
        {
            // Two gates deep, and one with parameters that do not fit.
            Nodes =
            [
                .. graph.Nodes.Select(node => node.Id switch
                {
                    "n-guarantor" => node with { Rule = "loan.no-such-rule" },
                    "n-country" => node with { Parameters = null },
                    _ => node,
                }),
            ],
        };

        var answer = await PostOkAsync(viewer, Validate, Entities.Text(graph));

        var summaries = Summaries(answer);
        Assert.Contains("rule-unknown/error/n-guarantor", summaries);
        Assert.Contains("parameters-invalid/error/n-country", summaries);
        var messages = answer.GetProperty("problems").EnumerateArray()
            .Select(problem => problem.GetProperty("message").GetString()!)
            .ToList();
        Assert.DoesNotContain(messages, message => message.Contains("expression", StringComparison.Ordinal));
        Assert.DoesNotContain(messages, message => message.Contains("children[", StringComparison.Ordinal));
        Assert.DoesNotContain(messages, message => message.Length == 0 || message[0] is ':' or '.' or ' ');
    }

    [Fact]
    public async Task With_structural_errors_each_leaf_is_still_checked()
    {
        await using var host = await HostAsync(server);
        using var viewer = await host.ViewerAsync();

        // The AND has no input, so nothing can be built from the decision; three leaves are not connected.
        var graph = new CanvasGraph(
            1, "loan-application", EvaluationModes.ShortCircuit,
            [
                new("decision", GraphNodeTypes.Decision, new(0, 0), null, null, null, null),
                new("n-and", GraphNodeTypes.Gate, new(0, 0), GateOperators.And, null, null, null),
                Rule("n-unknown", "loan.no-such-rule"),
                Rule("n-params", "applicant.country-in"),
                Condition("n-missing", 9),
            ],
            [new("e1", "n-and", "decision", null)]);

        var answer = await PostOkAsync(viewer, Validate, Entities.Text(graph));

        var problems = Summaries(answer);
        Assert.Contains("gate-min-inputs/error/n-and", problems);
        Assert.Contains("node-detached/error/n-unknown", problems);
        Assert.Contains("rule-unknown/error/n-unknown", problems);
        Assert.Contains("parameters-invalid/error/n-params", problems);
        Assert.Contains("condition-unknown/error/n-missing", problems);
        Assert.Equal(problems.Distinct(), problems);

        // The place in the expression Studio made up for the check means nothing to the user.
        Assert.DoesNotContain(
            answer.GetProperty("problems").EnumerateArray(),
            problem => problem.GetProperty("message").GetString()!.StartsWith("expression", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_detached_leaf_is_checked_beside_the_connected_tree()
    {
        await using var host = await HostAsync(server);
        using var viewer = await host.ViewerAsync();
        var graph = With(SpecGraph(), Rule("n-stray", "loan.no-such-rule"));

        var problems = Summaries(await PostOkAsync(viewer, Validate, Entities.Text(graph)));

        Assert.Equal(
            ["node-detached/error/n-stray", "rule-unknown/error/n-stray", "no-test-cases/warning/"], problems);
    }

    [Fact]
    public async Task More_leaves_than_one_engine_expression_may_have_are_all_checked()
    {
        await using var host = await HostAsync(server);
        using var viewer = await host.ViewerAsync();
        var leaves = Enumerable.Range(0, 450).Select(i => Rule($"n-x{i}", "loan.no-such-rule")).ToArray();
        var graph = With(Single(), leaves);

        var problems = Summaries(await PostOkAsync(viewer, Validate, Entities.Text(graph)));

        // The last request holds the last leaves, fewer than the engine's limit of 100 errors in an answer.
        Assert.Contains("rule-unknown/error/n-x449", problems);
        Assert.DoesNotContain(problems, p => p.StartsWith("limits-exceeded/", StringComparison.Ordinal));
    }

    [Fact]
    public async Task An_older_condition_version_is_a_warning()
    {
        await using var host = await HostAsync(server);
        using var viewer = await host.ViewerAsync();

        var problems = Summaries(await PostOkAsync(viewer, Validate, Entities.Text(OnlyCondition(1))));

        Assert.Equal(["condition-outdated/warning/n-1", "no-test-cases/warning/"], problems);
    }

    [Fact]
    public async Task A_deprecated_code_rule_is_a_warning()
    {
        await using var database = await server.CreateDatabaseAsync();
        await using var api = new StudioApi().WithDatabase(database).WithEngine(new StubEngine((request, _) =>
            Task.FromResult(StubEngine.Response(
                HttpStatusCode.OK,
                request.Method == HttpMethod.Get
                    ? """
                      [{ "id": "loan.has-guarantor", "displayName": "Guarantor", "description": "",
                         "contextSchema": "loan-application", "parameterSchema": {}, "deprecated": true }]
                      """
                    : """{ "valid": true, "errors": [] }"""))));
        await using (var context = database.CreateContext())
        {
            context.RuleSets.Add(Entities.RuleSet());
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        using var viewer = await api.CreateClientAsync("vic", StudioRoles.Viewer);

        var problems = Summaries(await PostOkAsync(viewer, Validate, Entities.Text(Single())));

        Assert.Equal(["rule-deprecated/warning/n-1", "no-test-cases/warning/"], problems);
    }

    [Fact]
    public async Task The_duration_is_measured()
    {
        await using var host = await HostAsync(server);
        using var viewer = await host.ViewerAsync();
        var factory = host.Api.Services.GetRequiredService<IMeterFactory>();
        var measured = new List<double>();
        using var listener = new MeterListener
        {
            InstrumentPublished = (instrument, meters) =>
            {
                if (instrument.Name == "studio.validation.duration"
                    && ReferenceEquals(instrument.Meter.Scope, factory))
                {
                    meters.EnableMeasurementEvents(instrument);
                }
            },
        };
        listener.SetMeasurementEventCallback<double>((_, value, _, _) => measured.Add(value));
        listener.Start();

        await PostOkAsync(viewer, Validate, Entities.Text(SpecGraph()));

        Assert.True(Assert.Single(measured) > 0);
    }

    [Fact]
    public async Task A_malformed_graph_is_request_invalid_with_its_problems()
    {
        await using var host = await HostAsync(server);
        using var viewer = await host.ViewerAsync();
        var graph = Single() with { Edges = [new("e1", "nowhere", "decision", null)] };

        using var response = await SendAsync(viewer, HttpMethod.Post, Validate, Entities.Text(graph));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.ReadJsonAsync();
        Assert.Equal("definition-invalid", body.GetProperty("problems")[0].GetProperty("code").GetString());
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{ nope")]
    [InlineData("""{ "contextSchema": "a\u0000b" }""")]
    [InlineData("""{ "contextSchema": "\ud800" }""")]
    public async Task A_hostile_body_is_400(string body)
    {
        await using var host = await HostAsync(server);
        using var viewer = await host.ViewerAsync();

        using var response = await SendAsync(viewer, HttpMethod.Post, Validate, body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("request-invalid", await response.ReadProblemTypeAsync());
    }

    [Fact]
    public async Task A_huge_number_in_parameters_is_400()
    {
        await using var host = await HostAsync(server);
        using var viewer = await host.ViewerAsync();
        var body = Entities.Text(With(Single(), Rule("n-2", "applicant.minimum-age", """{ "age": 77 }""")))
            .Replace("77", "1e200000", StringComparison.Ordinal);
        Assert.Contains("1e200000", body, StringComparison.Ordinal);

        using var response = await SendAsync(viewer, HttpMethod.Post, Validate, body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Another_context_schema_is_400_and_an_unknown_rule_set_404()
    {
        await using var host = await HostAsync(server);
        using var viewer = await host.ViewerAsync();

        using var other = await SendAsync(
            viewer, HttpMethod.Post, Validate, Entities.Text(CanvasGraph.Empty("something-else")));
        using var unknown = await SendAsync(
            viewer, HttpMethod.Post, "/api/v1/rule-sets/none/draft/validate", Entities.Text(Single()));

        Assert.Equal(HttpStatusCode.BadRequest, other.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    [Fact]
    public async Task The_service_checks_a_malformed_graph_without_the_engine()
    {
        await using var host = await HostAsync(server);
        await using var scope = host.Api.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<GraphValidationService>();
        var before = host.EngineRequests.Count;

        var problems = await service.ValidateAsync(
            Entities.RuleSet(), Single() with { Nodes = [] }, TestContext.Current.CancellationToken);

        Assert.NotEmpty(problems);
        Assert.All(problems, problem => Assert.Equal("definition-invalid", problem.Code));
        Assert.Equal(before, host.EngineRequests.Count);
    }
}
