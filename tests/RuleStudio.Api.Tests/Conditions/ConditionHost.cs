using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RuleStudio.Api.Auth;
using RuleStudio.Api.Tests.Engine;
using RuleStudio.Api.Tests.Persistence;
using RuleStudio.Domain;
using static RuleStudio.Api.Tests.RuleSets.RuleSetHost;

namespace RuleStudio.Api.Tests.Conditions;

/// <summary>A Studio with its own database and the real engine, so definitions are checked as in production.</summary>
internal sealed class ConditionHost : IAsyncDisposable
{
    public const string Conditions = "/api/v1/conditions";
    public const string Adult = "applicant.is-adult";
    public const string One = $"{Conditions}/{Adult}";

    private readonly EngineInMemory _engine;

    private ConditionHost(StudioDatabase database, EngineInMemory engine)
    {
        Database = database;
        _engine = engine;
    }

    public StudioDatabase Database { get; }

    public StudioApi Api => _engine.Studio;

    /// <summary>The path of every request Studio sent to the engine.</summary>
    public List<string> EngineRequests => _engine.Requests;

    public static async Task<ConditionHost> CreateAsync(
        StudioDatabaseServer server, Action<IServiceCollection>? configure = null, string? failingRule = null)
    {
        var database = await server.CreateDatabaseAsync();
        var engine = new EngineInMemory(failingRule);
        engine.Studio.WithDatabase(database);
        if (configure is not null)
        {
            engine.Studio.WithServices(configure);
        }

        return new ConditionHost(database, engine);
    }

    public Task<HttpClient> EditorAsync(string user = "eve") => Api.CreateClientAsync(user, StudioRoles.Editor);

    public Task<HttpClient> ViewerAsync(string user = "vic") => Api.CreateClientAsync(user, StudioRoles.Viewer);

    public static string Clauses(int age = 18) =>
        $$"""[{ "field": "applicant.age", "operator": "gte", "value": {{age}} }]""";

    public static string NewCondition(
        string id = Adult, string name = "Applicant is an adult", string? clauses = null, string match = "all",
        string schema = "loan-application") =>
        $$"""
        { "id": {{Quote(id)}}, "name": {{Quote(name)}}, "description": "Legal age", "contextSchema": {{Quote(schema)}},
          "match": {{Quote(match)}}, "clauses": {{clauses ?? Clauses()}} }
        """;

    public static string NewVersion(
        string name = "Applicant is an adult", string? clauses = null, string? comment = null,
        string extra = "") =>
        $$"""
        { "name": {{Quote(name)}}, "match": "any", "clauses": {{clauses ?? Clauses(21)}},
          "comment": {{Quote(comment)}}{{extra}} }
        """;

    public static async Task CreateConditionAsync(
        HttpClient editor, string id = Adult, string name = "Applicant is an adult")
    {
        using var response = await SendAsync(editor, HttpMethod.Post, Conditions, NewCondition(id, name));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    public static async Task<JsonElement> GetAsync(HttpClient client, string path)
    {
        using var response = await client.GetPathAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadJsonAsync();
    }

    /// <summary>A rule set with the graph as its draft, or no draft when the graph is null.</summary>
    public async Task AddRuleSetAsync(string id, CanvasGraph? draft, string? name = null, bool archived = false)
    {
        await using var context = Database.CreateContext();
        context.RuleSets.Add(new RuleSet
        {
            Id = id,
            Name = name ?? id,
            ContextSchema = "loan-application",
            CreatedAt = Entities.Now,
            CreatedBy = "ann",
            ArchivedAt = archived ? Entities.Now : null,
            ArchivedBy = archived ? "ann" : null,
        });
        if (draft is not null)
        {
            context.Drafts.Add(new RuleSetDraft
            {
                RuleSetId = id,
                Graph = draft,
                UpdatedAt = Entities.Now,
                UpdatedBy = "ann",
            });
        }

        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    public async Task AddVersionAsync(
        string ruleSetId, int version, CanvasGraph graph,
        RuleSetVersionStatus status = RuleSetVersionStatus.Published)
    {
        await using var context = Database.CreateContext();
        context.Versions.Add(new RuleSetVersion
        {
            RuleSetId = ruleSetId,
            Version = version,
            ContextSchema = "loan-application",
            EvaluationMode = EvaluationModes.ShortCircuit,
            Expression = Entities.Json("""{ "kind": "rule", "rule": "loan.has-guarantor" }"""),
            Graph = graph,
            Status = status,
            Comment = $"Version {version}",
            PublishedAt = Entities.Now,
            PublishedBy = "pat",
        });
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>A graph with one condition node per pinned version.</summary>
    public static CanvasGraph Using(params (string Id, int Version)[] pins) => new(
        CanvasGraph.CurrentSchemaVersion,
        "loan-application",
        EvaluationModes.ShortCircuit,
        [
            new("decision", GraphNodeTypes.Decision, new(0, 0), null, null, null, null),
            .. pins.Select((pin, i) => new GraphNode(
                $"n-{i}", GraphNodeTypes.Condition, new(0, 0), null, new(pin.Id, pin.Version), null, null)),
        ],
        []);

    public async Task<IReadOnlyList<AuditEvent>> AuditAsync()
    {
        await using var context = Database.CreateContext();
        return await context.AuditEvents.OrderBy(item => item.Id).ToListAsync(TestContext.Current.CancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        await _engine.DisposeAsync();
        await Database.DisposeAsync();
    }

    private static string Quote(string? value) => JsonSerializer.Serialize(value);
}
