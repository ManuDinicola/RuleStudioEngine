using System.Text.Json;
using RulesEngine.Api.Evaluations;

namespace RulesEngine.Api.Tests;

/// <summary>The published contract must agree with what the API accepts and returns.</summary>
public sealed class OpenApiContractTests : IAsyncLifetime
{
    private JsonElement _document;

    public async ValueTask InitializeAsync()
    {
        using var api = new TestApi();
        _document = (await api.GetAsync("/openapi/v1.json")).Json;
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public void Only_the_context_of_an_evaluation_request_is_always_required() =>
        Assert.Equal(["context"], Required(RequestSchema("/api/v1/evaluations")));

    [Fact]
    public void A_rule_set_definition_requires_only_id_version_context_schema_and_expression() =>
        Assert.Equal(
            ["contextSchema", "expression", "id", "version"],
            Required(RequestSchema("/api/v1/rulesets/validate")));

    [Fact]
    public void Response_fields_that_may_be_absent_are_not_required()
    {
        var response = Resolve(Path("/api/v1/evaluations").GetProperty("post").GetProperty("responses")
            .GetProperty("200").GetProperty("content").GetProperty("application/json").GetProperty("schema"));
        Assert.Equal(["decision", "durationMs", "evaluationId"], Required(response));

        var entry = _document.GetProperty("components").GetProperty("schemas").GetProperty("TraceEntryResponse");
        Assert.Equal(["node", "path", "result"], Required(entry));
    }

    [Fact]
    public void Trace_entries_and_validation_errors_describe_the_node_id_and_the_code()
    {
        var schemas = _document.GetProperty("components").GetProperty("schemas");

        var entry = schemas.GetProperty("TraceEntryResponse");
        Assert.True(entry.GetProperty("properties").TryGetProperty("nodeId", out _));
        var error = schemas.GetProperty("ValidationError");
        Assert.Equal(["code", "location", "message"], Required(error));
        Assert.True(error.GetProperty("properties").TryGetProperty("nodeId", out _));
    }

    [Fact]
    public void Numbers_are_not_described_as_strings()
    {
        var checkedTypes = 0;
        AssertNoNumericString(_document, ref checkedTypes);
        Assert.True(checkedTypes > 0);
    }

    [Fact]
    public void The_version_query_parameter_is_an_integer()
    {
        var parameter = Path("/api/v1/rulesets/{id}").GetProperty("get").GetProperty("parameters")
            .EnumerateArray().Single(item => item.GetProperty("name").GetString() == "version");

        var schema = parameter.GetProperty("schema");
        Assert.Equal("integer", schema.GetProperty("type").GetString());
        Assert.False(parameter.TryGetProperty("required", out var required) && required.GetBoolean());
    }

    private static void AssertNoNumericString(JsonElement element, ref int checkedTypes)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            if (element.TryGetProperty("type", out var type) && type.ValueKind != JsonValueKind.Object)
            {
                var names = type.ValueKind == JsonValueKind.Array
                    ? type.EnumerateArray().Select(item => item.GetString()).ToArray()
                    : type.ValueKind == JsonValueKind.String ? [type.GetString()] : [];
                if (names.Contains("integer") || names.Contains("number"))
                {
                    checkedTypes++;
                    Assert.DoesNotContain("string", names);
                }
            }

            foreach (var property in element.EnumerateObject())
            {
                AssertNoNumericString(property.Value, ref checkedTypes);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                AssertNoNumericString(item, ref checkedTypes);
            }
        }
    }

    private static string[] Required(JsonElement schema) =>
        schema.TryGetProperty("required", out var required)
            ? [.. required.EnumerateArray().Select(name => name.GetString()!).Order(StringComparer.Ordinal)]
            : [];

    private JsonElement Path(string path) => _document.GetProperty("paths").GetProperty(path);

    private JsonElement RequestSchema(string path) =>
        Resolve(Path(path).GetProperty("post").GetProperty("requestBody").GetProperty("content")
            .GetProperty("application/json").GetProperty("schema"));

    private JsonElement Resolve(JsonElement schema) =>
        schema.TryGetProperty("$ref", out var reference)
            ? _document.GetProperty("components").GetProperty("schemas")
                .GetProperty(reference.GetString()!.Split('/')[^1])
            : schema;
}
