using System.Text.Json;
using System.Text.Json.Nodes;

namespace RuleStudio.Api.Tests.Contract;

/// <summary>
/// The OpenAPI document is the contract of the SPA: its client is generated from the committed snapshot,
/// <c>src/RuleStudio.Web/openapi.json</c>. Set <c>UPDATE_OPENAPI=1</c> to rewrite the snapshot.
/// </summary>
public class OpenApiContractTests
{
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true, NewLine = "\n" };

    [Fact]
    public async Task The_served_document_is_the_committed_one()
    {
        var served = await ServedAsync();
        var path = Path.Combine(RepositoryRoot(), "src", "RuleStudio.Web", "openapi.json");

        if (Environment.GetEnvironmentVariable("UPDATE_OPENAPI") == "1")
        {
            await File.WriteAllTextAsync(
                path, served.ToJsonString(Indented) + "\n", TestContext.Current.CancellationToken);
        }

        var committed = File.Exists(path)
            ? JsonNode.Parse(await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken))
            : null;

        Assert.True(
            JsonNode.DeepEquals(committed, served),
            "The API no longer matches src/RuleStudio.Web/openapi.json. Update it and the SPA's types:\n"
            + "  PowerShell: $env:UPDATE_OPENAPI='1'; dotnet test tests/RuleStudio.Api.Tests "
            + "--filter FullyQualifiedName~OpenApiContractTests; Remove-Item Env:UPDATE_OPENAPI\n"
            + "  then: npm run gen:api (in src/RuleStudio.Web), and commit both files.");
    }

    [Fact]
    public async Task Every_operation_has_an_id_and_typed_responses()
    {
        var served = await ServedAsync();
        var ids = new List<string>();
        var untyped = new List<string>();

        foreach (var (path, item) in served["paths"]!.AsObject())
        {
            foreach (var (method, operation) in item!.AsObject())
            {
                var id = operation!["operationId"]?.GetValue<string>();
                Assert.False(string.IsNullOrEmpty(id), $"{method} {path} has no operationId.");
                ids.Add(id!);

                var responses = operation["responses"]!.AsObject();
                Assert.Contains(responses, response => response.Key.StartsWith('2'));
                foreach (var (status, response) in responses)
                {
                    var type = status.StartsWith('2') ? "application/json" : "application/problem+json";
                    if (status != "204" && response!["content"]?[type]?["schema"] is null)
                    {
                        untyped.Add($"{id} {status}");
                    }
                }
            }
        }

        Assert.Empty(untyped);
        Assert.Equal(ids.Count, ids.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public async Task The_document_gives_the_client_exact_types()
    {
        var served = await ServedAsync();
        var schemas = served["components"]!["schemas"]!;

        // The address of the server that happened to serve it is not part of the contract.
        Assert.Null(served["servers"]);

        // A number is a number, although the web defaults of the serializer would also read it from a string.
        Assert.Equal("integer", schemas["TestCaseRunSummary"]!["properties"]!["passed"]!["type"]!.ToString());
        Assert.Equal("number", schemas["GraphPosition"]!["properties"]!["x"]!["type"]!.ToString());

        // A member that is left out when it is null is optional.
        Assert.Equal(["id", "type", "position"], Strings(schemas["GraphNode"]!["required"]!));
        Assert.Equal(["id", "source", "target"], Strings(schemas["GraphEdge"]!["required"]!));
        Assert.Equal(["caseId", "name", "expected", "passed"], Strings(schemas["TestCaseRunResult"]!["required"]!));

        var draft = served["paths"]!["/api/v1/rule-sets/{id}/draft"]!;
        Assert.True(IfMatch(draft["put"]!)!["required"]!.GetValue<bool>());
        Assert.NotNull(IfMatch(draft["delete"]!));
        Assert.NotNull(draft["get"]!["responses"]!["200"]!["headers"]!["ETag"]);
        Assert.NotNull(draft["put"]!["responses"]!["200"]!["headers"]!["ETag"]);
    }

    private static string[] Strings(JsonNode array) => [.. array.AsArray().Select(item => item!.GetValue<string>())];

    private static JsonNode? IfMatch(JsonNode operation) => operation["parameters"]!.AsArray()
        .SingleOrDefault(parameter => parameter!["in"]!.GetValue<string>() == "header"
            && parameter["name"]!.GetValue<string>() == "If-Match");

    private static async Task<JsonNode> ServedAsync()
    {
        await using var api = new StudioApi();
        using var client = api.CreateAnonymousClient();
        using var response = await client.GetPathAsync("/openapi/v1.json");
        response.EnsureSuccessStatusCode();
        return JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "RulesEngine.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("RulesEngine.slnx was not found.");
    }
}
