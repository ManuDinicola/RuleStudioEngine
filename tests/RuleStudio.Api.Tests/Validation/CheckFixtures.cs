using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using RuleStudio.Api.Tests.Conditions;
using RuleStudio.Api.Tests.Persistence;
using RuleStudio.Domain;
using static RuleStudio.Api.Tests.Conditions.ConditionHost;
using static RuleStudio.Api.Tests.RuleSets.RuleSetHost;

namespace RuleStudio.Api.Tests.Validation;

/// <summary>The rule set of the specification: the graph of SPEC 2 section 10 and the context of SPEC 1 6.1.</summary>
internal static class CheckFixtures
{
    public const string Set = "loan";
    public const string SetPath = "/api/v1/rule-sets/loan";
    public const string Validate = $"{SetPath}/draft/validate";
    public const string TestRun = $"{SetPath}/draft/test-run";
    public const string Cases = $"{SetPath}/test-cases";
    public const string Run = $"{Cases}/run";

    public const string SpecContext = """
        { "applicant": { "age": 34, "countryCode": "FR", "isBlacklisted": false }, "amount": 25000, "hasGuarantor": true }
        """;

    private const string SpecGraphJson = """
        {
          "schemaVersion": 1,
          "contextSchema": "loan-application",
          "evaluationMode": "ShortCircuit",
          "nodes": [
            { "id": "decision", "type": "decision", "position": { "x": 980, "y": 200 } },
            { "id": "n-and", "type": "gate", "operator": "and", "position": { "x": 780, "y": 200 } },
            { "id": "n-adult", "type": "condition", "condition": { "id": "applicant.is-adult", "version": 2 }, "position": { "x": 60, "y": 40 } },
            { "id": "n-or", "type": "gate", "operator": "or", "position": { "x": 540, "y": 200 } },
            { "id": "n-country", "type": "codeRule", "rule": "applicant.country-in", "parameters": { "countries": ["BE", "LU", "NL"] }, "position": { "x": 60, "y": 160 } },
            { "id": "n-guarantor", "type": "codeRule", "rule": "loan.has-guarantor", "position": { "x": 60, "y": 260 } },
            { "id": "n-not", "type": "gate", "operator": "not", "position": { "x": 540, "y": 360 } },
            { "id": "n-blacklisted", "type": "codeRule", "rule": "applicant.is-blacklisted", "position": { "x": 60, "y": 360 } }
          ],
          "edges": [
            { "id": "e1", "source": "n-and", "target": "decision" },
            { "id": "e2", "source": "n-adult", "target": "n-and", "order": 10 },
            { "id": "e3", "source": "n-or", "target": "n-and", "order": 20 },
            { "id": "e4", "source": "n-not", "target": "n-and", "order": 30 },
            { "id": "e5", "source": "n-country", "target": "n-or", "order": 10 },
            { "id": "e6", "source": "n-guarantor", "target": "n-or", "order": 20 },
            { "id": "e7", "source": "n-blacklisted", "target": "n-not", "order": 10 }
          ]
        }
        """;

    public static CanvasGraph SpecGraph() =>
        JsonSerializer.Deserialize<CanvasGraph>(SpecGraphJson, JsonSerializerOptions.Web)!;

    /// <summary>A graph of one code rule connected to the decision.</summary>
    public static CanvasGraph Single(string rule = "loan.has-guarantor") => new(
        CanvasGraph.CurrentSchemaVersion,
        "loan-application",
        EvaluationModes.ShortCircuit,
        [
            new("decision", GraphNodeTypes.Decision, new(0, 0), null, null, null, null),
            new("n-1", GraphNodeTypes.CodeRule, new(0, 0), null, null, rule, null),
        ],
        [new("e1", "n-1", "decision", null)]);

    public static string TestRunBody(CanvasGraph graph, string context = SpecContext) =>
        $$"""{ "graph": {{Entities.Text(graph)}}, "context": {{context}} }""";

    public static string Case(string name, string context = SpecContext, bool expected = true) =>
        $$"""
        { "name": {{JsonSerializer.Serialize(name)}}, "context": {{context}},
          "expectedDecision": {{(expected ? "true" : "false")}} }
        """;

    /// <summary>The condition in two versions and the rule set with the graph as its draft.</summary>
    public static async Task<ConditionHost> HostAsync(
        StudioDatabaseServer server,
        CanvasGraph? draft = null,
        string? failingRule = null,
        Action<IServiceCollection>? configure = null)
    {
        var host = await ConditionHost.CreateAsync(server, configure, failingRule);
        using var editor = await host.EditorAsync();
        await CreateConditionAsync(editor);
        var second = new JsonObject
        {
            ["name"] = "Applicant is an adult",
            ["match"] = "all",
            ["clauses"] = JsonNode.Parse(Clauses()),
        };
        using var response = await SendAsync(editor, HttpMethod.Post, $"{One}/versions", second.ToJsonString());
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        await host.AddRuleSetAsync(Set, draft ?? SpecGraph());
        return host;
    }

    public static async Task<JsonElement> PostOkAsync(HttpClient client, string path, string? body = null)
    {
        using var response = await SendAsync(client, HttpMethod.Post, path, body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadJsonAsync();
    }

    public static async Task<string> CreateCaseAsync(
        HttpClient editor, string name, string context = SpecContext, bool expected = true)
    {
        using var response = await SendAsync(editor, HttpMethod.Post, Cases, Case(name, context, expected));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.ReadJsonAsync()).GetProperty("id").GetString()!;
    }

    /// <summary>Each problem as <c>code/severity/nodeId</c>.</summary>
    public static IReadOnlyList<string> Summaries(JsonElement answer) =>
    [
        .. answer.GetProperty("problems").EnumerateArray().Select(problem =>
            $"{problem.GetProperty("code").GetString()}/{problem.GetProperty("severity").GetString()}"
            + $"/{problem.GetProperty("nodeId").GetString()}"),
    ];
}
