using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace RulesEngine.Api.Tests;

/// <summary>Runs every file of <c>tests/scenarios</c> through the API. See the README in that folder.</summary>
public sealed class ScenarioTests
{
    private static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "scenarios");

    private static readonly string[] Modes = ["ShortCircuit", "Full"];

    public static TheoryData<string, string> Scenarios()
    {
        var data = new TheoryData<string, string>();
        foreach (var path in Directory.EnumerateFiles(Folder, "*.json").Order(StringComparer.Ordinal))
        {
            foreach (var mode in Modes)
            {
                data.Add(Path.GetFileName(path), mode);
            }
        }

        return data;
    }

    [Fact]
    public void The_scenario_folder_is_not_empty() => Assert.NotEmpty(Directory.EnumerateFiles(Folder, "*.json"));

    [Theory]
    [MemberData(nameof(Scenarios))]
    public async Task The_decision_is_the_expected_one(string file, string mode)
    {
        var scenario = Scenario.Parse(
            file, await File.ReadAllTextAsync(Path.Combine(Folder, file), TestContext.Current.CancellationToken));
        using var api = new TestApi();
        var request = new JsonObject
        {
            ["context"] = JsonNode.Parse(scenario.Context.GetRawText()),
            ["options"] = new JsonObject { ["evaluationMode"] = mode },
        };

        if (scenario.RuleSet is { } ruleSet)
        {
            var validation = await api.PostAsync("/api/v1/rulesets/validate", ruleSet.GetRawText());
            Assert.True(validation.Json.GetProperty("valid").GetBoolean(), $"{file}: {validation.Text}");
            request["expression"] = JsonNode.Parse(ruleSet.GetProperty("expression").GetRawText());
            request["contextSchema"] = ruleSet.GetProperty("contextSchema").GetString();
        }
        else
        {
            request["ruleSetId"] = scenario.RuleSetId;
            request["ruleSetVersion"] = scenario.RuleSetVersion;
        }

        var response = await api.PostAsync(Requests.Evaluations, request.ToJsonString());

        Assert.True(response.Status == HttpStatusCode.OK, $"{file}: {response.Text}");
        Assert.True(
            scenario.ExpectedDecision == response.Json.GetProperty("decision").GetBoolean(),
            $"{file} in {mode} mode: expected decision {scenario.ExpectedDecision}.");
    }

    [Theory]
    [InlineData("{")]
    [InlineData("[]")]
    [InlineData("""{ "context": {}, "expectedDecision": true }""")]
    [InlineData("""{ "ruleSetId": "a", "ruleSet": {}, "context": {}, "expectedDecision": true }""")]
    [InlineData("""{ "ruleSetId": "a", "context": {} }""")]
    [InlineData("""{ "ruleSetId": "a", "context": {}, "expectedDecision": "true" }""")]
    [InlineData("""{ "ruleSetId": "a", "expectedDecision": true }""")]
    [InlineData("""{ "ruleSetId": "a", "context": {}, "expectedDecision": true, "expected": false }""")]
    public void A_malformed_scenario_fails_with_its_file_name(string text)
    {
        var thrown = Assert.Throws<FormatException>(() => Scenario.Parse("broken.json", text));

        Assert.StartsWith("broken.json: ", thrown.Message, StringComparison.Ordinal);
    }
}
