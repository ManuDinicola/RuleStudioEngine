using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using RuleStudio.Api.Tests.Conditions;
using RuleStudio.Api.Tests.Persistence;
using RuleStudio.Api.Tests.Publishing;
using RuleStudio.Domain;
using static RuleStudio.Api.Tests.Conditions.ConditionHost;
using static RuleStudio.Api.Tests.Publishing.PublishHost;
using static RuleStudio.Api.Tests.RuleSets.RuleSetHost;
using static RuleStudio.Api.Tests.Validation.CheckFixtures;

namespace RuleStudio.Api.Tests.ImportExport;

/// <summary>Export and import in the SPEC 1 format (SPEC 2 sections 10 and 11).</summary>
public sealed class ImportExportTests(StudioDatabaseServer server)
{
    private const string Import = $"{Sets}/import";
    private const string Export = $"{SetPath}/export";

    private const string Minor = """
        { "applicant": { "age": 16, "countryCode": "BE", "isBlacklisted": false }, "amount": 1, "hasGuarantor": true }
        """;

    [Fact]
    public async Task An_export_imported_again_gives_the_same_expression_and_the_same_test_results()
    {
        await using var host = await PublishHost.CreateAsync(server);
        using var editor = await host.EditorAsync();
        using var publisher = await host.PublisherAsync();
        using var viewer = await host.ViewerAsync();
        await CreateAdultTwiceAsync(editor);
        var etag = await SaveAsync(editor, SpecGraph());
        await CreateCaseAsync(editor, "spec");
        await CreateCaseAsync(editor, "minor", Minor, expected: false);
        using var published = await PublishAsync(publisher, etag);
        Assert.Equal(HttpStatusCode.Created, published.StatusCode);

        var exported = await ReadAsync(viewer, Export);

        Assert.Equal(
            ["id", "version", "contextSchema", "evaluationMode", "expression"],
            exported.EnumerateObject().Select(member => member.Name));
        Assert.Equal("loan", exported.GetProperty("id").GetString());
        Assert.Equal(1, exported.GetProperty("version").GetInt32());

        using var imported = await ImportAsync(editor, "loan-copy", exported.GetRawText(), "A copy");

        Assert.Equal(HttpStatusCode.Created, imported.StatusCode);
        Assert.Equal("/api/v1/rule-sets/loan-copy", imported.Headers.Location!.OriginalString);
        var created = await imported.ReadJsonAsync();
        Assert.Equal("loan-copy", created.GetProperty("id").GetString());
        Assert.Equal("A copy", created.GetProperty("description").GetString());
        Assert.True(created.GetProperty("hasDraft").GetBoolean());

        // The condition was there already: no version was added.
        Assert.Equal(2, await host.CountAsync("condition_version"));

        const string Copy = $"{Sets}/loan-copy";
        var (draft, copyEtag) = await GetDraftAsync(editor, "loan-copy");
        Assert.All(
            draft.GetProperty("graph").GetProperty("nodes").EnumerateArray(),
            node => Assert.Equal(0, node.GetProperty("position").GetProperty("x").GetDouble()));
        foreach (var (name, context, expected) in new[] { ("spec", SpecContext, true), ("minor", Minor, false) })
        {
            using var added = await SendAsync(
                editor, HttpMethod.Post, $"{Copy}/test-cases", Case(name, context, expected));
            Assert.Equal(HttpStatusCode.Created, added.StatusCode);
        }

        var original = await PostOkAsync(viewer, $"{Run}?version=1");
        var onCopy = await PostOkAsync(viewer, $"{Copy}/test-cases/run");
        Assert.Equal(Results(original), Results(onCopy));

        using var second = await SendAsync(publisher, HttpMethod.Post, $"{Copy}/publish", PublishBody(copyEtag));
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        var again = await ReadAsync(viewer, $"{Copy}/export");
        Assert.Equal("A copy", again.GetProperty("description").GetString());
        AssertSameJson(exported.GetProperty("expression"), again.GetProperty("expression"));
    }

    [Fact]
    public async Task Export_gives_the_active_version_or_the_one_asked_for()
    {
        await using var host = await PublishHost.CreateAsync(server);
        using var editor = await host.EditorAsync();
        using var publisher = await host.PublisherAsync();
        using var viewer = await host.ViewerAsync();
        await AssertNotFoundAsync(viewer, Export);
        using var first = await PublishAsync(publisher, await PublishableAsync(editor));
        Assert.Equal(2, await PublishGraphAsync(editor, publisher, Single()));

        Assert.Equal(2, (await ReadAsync(viewer, Export)).GetProperty("version").GetInt32());
        Assert.Equal(1, (await ReadAsync(viewer, $"{Export}?version=1")).GetProperty("version").GetInt32());
        using var retired = await SendAsync(publisher, HttpMethod.Post, $"{VersionPath(2)}/retire", RetireBody());
        Assert.Equal(HttpStatusCode.OK, retired.StatusCode);
        Assert.Equal(1, (await ReadAsync(viewer, Export)).GetProperty("version").GetInt32());
        Assert.Equal(2, (await ReadAsync(viewer, $"{Export}?version=2")).GetProperty("version").GetInt32());

        await AssertNotFoundAsync(viewer, $"{Export}?version=9");
        await AssertNotFoundAsync(viewer, $"{Export}?version=0");
        await AssertNotFoundAsync(viewer, $"{Sets}/none/export");
        await AssertNotFoundAsync(viewer, $"{Sets}/Not_A_Slug/export");
        using var bad = await viewer.GetPathAsync($"{Export}?version=x");
        await AssertProblemAsync(bad, HttpStatusCode.BadRequest, "request-invalid");
    }

    [Fact]
    public async Task Missing_conditions_are_created_and_different_content_becomes_a_new_version()
    {
        await using var host = await PublishHost.CreateAsync(server);
        using var editor = await host.EditorAsync();
        await CreateConditionAsync(editor);

        // Version 7 differs from the stored version 1; version 8 is the stored one with its members reordered.
        // Versions 3 and 4 of the missing condition have the same content.
        var definition = Definition($$"""
            { "id": "x", "kind": "and", "children": [
              {{ConditionNode("a", 10, Adult, 7, 21)}},
              { "id": "b", "order": 20, "kind": "condition", "condition": { "id": "{{Adult}}", "version": 8,
                "match": "all", "clauses": [{ "value": 18, "operator": "gte", "field": "applicant.age" }] } },
              {{ConditionNode("c", 30, "applicant.is-senior", 3, 65)}},
              {{ConditionNode("d", 40, "applicant.is-senior", 4, 65)}}
            ] }
            """);

        using var response = await ImportAsync(editor, "copy", definition);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var (draft, _) = await GetDraftAsync(editor, "copy");
        Assert.Equal(
            ["a:applicant.is-adult/2", "b:applicant.is-adult/1", "c:applicant.is-senior/1", "d:applicant.is-senior/1"],
            draft.GetProperty("graph").GetProperty("nodes").EnumerateArray()
                .Where(node => node.GetProperty("type").GetString() == "condition")
                .Select(node => $"{node.GetProperty("id").GetString()}:"
                    + $"{node.GetProperty("condition").GetProperty("id").GetString()}/"
                    + $"{node.GetProperty("condition").GetProperty("version").GetInt32()}")
                .Order(StringComparer.Ordinal));
        var senior = await ReadAsync(editor, $"{ConditionHost.Conditions}/applicant.is-senior");
        Assert.Equal("applicant.is-senior", senior.GetProperty("name").GetString());
        Assert.Equal(1, senior.GetProperty("latestVersion").GetInt32());
        var adult = await ReadAsync(editor, One);
        Assert.Equal(2, adult.GetProperty("latestVersion").GetInt32());
        Assert.Equal("Applicant is an adult", adult.GetProperty("name").GetString());
        Assert.Single(await host.AuditAsync(AuditAction.Imported));
        Assert.Equal(2, (await host.AuditAsync(AuditAction.ConditionCreated)).Count);
        var versioned = Assert.Single(await host.AuditAsync(AuditAction.ConditionVersionCreated));
        Assert.Equal((Adult, 2), (versioned.EntityId, versioned.EntityVersion!.Value));
    }

    [Fact]
    public async Task An_expression_deeper_than_the_default_JSON_depth_is_imported()
    {
        await using var host = await PublishHost.CreateAsync(server);
        using var editor = await host.EditorAsync();
        var node = """{ "kind": "rule", "order": 10, "rule": "loan.has-guarantor" }""";
        for (var i = 0; i < 60; i++)
        {
            node = $$"""{ "kind": "not", "order": 10, "children": [{{node}}] }""";
        }

        using var response = await ImportAsync(editor, "deep", Definition(node));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Theory]
    [InlineData("""{ "kind": "nand" }""")]
    [InlineData("""{ "kind": "rule" }""")]
    [InlineData("""
        { "kind": "condition", "condition": { "id": "applicant.is-adult", "version": 1, "match": "all",
          "clauses": [{ "field": "applicant.shoe-size", "operator": "gte", "value": 1 }] } }
        """)]
    [InlineData("""
        { "kind": "condition", "condition": { "id": "loan.has-guarantor", "version": 1, "match": "all",
          "clauses": [{ "field": "applicant.age", "operator": "gte", "value": 1 }] } }
        """)]
    public async Task A_definition_that_cannot_be_imported_is_422_and_stores_nothing(string expression)
    {
        await using var host = await PublishHost.CreateAsync(server, empty: true);
        using var editor = await host.EditorAsync();

        using var response = await ImportAsync(editor, "copy", Definition(expression));

        var problem = await AssertProblemAsync(response, HttpStatusCode.UnprocessableEntity, "import-invalid");
        Assert.NotEmpty(problem.GetProperty("problems").EnumerateArray());
        await AssertNothingStoredAsync(host);
    }

    [Fact]
    public async Task An_unknown_context_schema_or_an_archived_condition_is_422()
    {
        await using var host = await PublishHost.CreateAsync(server, empty: true);
        using var editor = await host.EditorAsync();
        using var unknown = await ImportAsync(
            editor, "copy", Definition("""{ "kind": "rule", "rule": "x" }""", schema: "nope"));
        await AssertProblemAsync(unknown, HttpStatusCode.UnprocessableEntity, "import-invalid");

        await CreateConditionAsync(editor);
        using var archived = await SendAsync(editor, HttpMethod.Post, $"{One}/archive");
        Assert.Equal(HttpStatusCode.NoContent, archived.StatusCode);
        using var response = await ImportAsync(editor, "copy", Definition(ConditionNode("a", 10, Adult, 1, 18)));
        await AssertProblemAsync(response, HttpStatusCode.UnprocessableEntity, "import-invalid");
        Assert.Equal(0, await host.CountAsync("rule_set"));
    }

    [Theory]
    [InlineData("""{ "name": "N", "definition": {} }""")]
    [InlineData("""{ "id": "Bad Id", "name": "N", "definition": {} }""")]
    [InlineData("""{ "id": "copy", "definition": {} }""")]
    [InlineData("""{ "id": "copy", "name": "a\u0000", "definition": {} }""")]
    [InlineData("""{ "id": "copy", "name": "N", "definition": { "contextSchema": "\ud800" } }""")]
    [InlineData("""{ "id": "copy", "name": "N", "definition": { "a\u0000": 1 } }""")]
    [InlineData("""{ "id": "copy", "name": "N", "definition": { "expression": { "parameters": [1e100000] } } }""")]
    [InlineData("""{ "id": "copy", "name": "N", "definition": { "version": 1e2147483648 } }""")]
    [InlineData("""{ "id": "copy", "name": "N" }""")]
    [InlineData("""[]""")]
    [InlineData("""{ """)]
    public async Task Bad_input_is_400(string body)
    {
        await using var host = await PublishHost.CreateAsync(server, empty: true);
        using var editor = await host.EditorAsync();

        using var response = await SendAsync(editor, HttpMethod.Post, Import, body);

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, "request-invalid");
        await AssertNothingStoredAsync(host);
    }

    [Fact]
    public async Task An_id_in_use_is_409_and_adds_no_condition()
    {
        await using var host = await PublishHost.CreateAsync(server);
        using var editor = await host.EditorAsync();

        using var response = await ImportAsync(editor, "loan", Definition(ConditionNode("a", 10, Adult, 1, 18)));

        await AssertProblemAsync(response, HttpStatusCode.Conflict, "conflict");
        Assert.Equal(0, await host.CountAsync("condition"));
    }

    private static async Task AssertNothingStoredAsync(PublishHost host)
    {
        foreach (var table in new[] { "rule_set", "rule_set_draft", "condition", "condition_version", "audit_event" })
        {
            Assert.Equal(0, await host.CountAsync(table));
        }
    }

    private static async Task CreateAdultTwiceAsync(HttpClient editor)
    {
        await CreateConditionAsync(editor);
        using var second = await SendAsync(
            editor, HttpMethod.Post, $"{One}/versions", NewVersion(clauses: Clauses()));
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
    }

    private static string Definition(string expression, string schema = Schema) =>
        $$"""{ "id": "source", "version": 4, "contextSchema": "{{schema}}", "expression": {{expression}} }""";

    private static string ConditionNode(string id, int order, string condition, int version, int age) =>
        $$"""
        { "id": "{{id}}", "order": {{order}}, "kind": "condition",
          "condition": { "id": "{{condition}}", "version": {{version}}, "match": "all", "clauses": {{Clauses(age)}} } }
        """;

    private static Task<HttpResponseMessage> ImportAsync(
        HttpClient editor, string id, string definition, string? description = null) =>
        SendAsync(
            editor,
            HttpMethod.Post,
            Import,
            $$"""
            { "id": "{{id}}", "name": "Imported", "description": {{JsonSerializer.Serialize(description)}},
              "definition": {{definition}} }
            """);

    private static async Task<JsonElement> ReadAsync(HttpClient client, string path)
    {
        using var response = await client.GetPathAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadJsonAsync();
    }

    private static async Task AssertNotFoundAsync(HttpClient client, string path)
    {
        using var response = await client.GetPathAsync(path);
        await AssertProblemAsync(response, HttpStatusCode.NotFound, "not-found");
    }

    private static string[] Results(JsonElement run) =>
    [
        .. run.GetProperty("results").EnumerateArray().Select(result =>
            $"{result.GetProperty("name").GetString()}:{result.GetProperty("passed").GetBoolean()}"),
    ];

    private static void AssertSameJson(JsonElement expected, JsonElement actual) =>
        Assert.True(
            JsonNode.DeepEquals(JsonNode.Parse(expected.GetRawText()), JsonNode.Parse(actual.GetRawText())),
            $"Expected {expected.GetRawText()}\nbut got {actual.GetRawText()}");
}
