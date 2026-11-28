using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RuleStudio.Api.Auth;
using RuleStudio.Api.Tests.Engine;
using RuleStudio.Api.Tests.Persistence;
using RuleStudio.Domain;

namespace RuleStudio.Api.Tests.RuleSets;

/// <summary>A Studio with its own database and an engine that knows the <c>loan-application</c> context schema.</summary>
internal sealed class RuleSetHost : IAsyncDisposable
{
    public const string Sets = "/api/v1/rule-sets";
    public const string Schema = "loan-application";

    private const string Schemas = """[{ "id": "loan-application", "name": "Loan application", "jsonSchema": {} }]""";

    private RuleSetHost(StudioDatabase database, StudioApi api)
    {
        Database = database;
        Api = api;
    }

    public StudioDatabase Database { get; }

    public StudioApi Api { get; }

    public static async Task<RuleSetHost> CreateAsync(
        StudioDatabaseServer server, Action<IServiceCollection>? configure = null)
    {
        var database = await server.CreateDatabaseAsync();
        var api = new StudioApi().WithDatabase(database)
            .WithEngine(new StubEngine((_, _) => Task.FromResult(StubEngine.Response(HttpStatusCode.OK, Schemas))));
        if (configure is not null)
        {
            api.WithServices(configure);
        }

        return new RuleSetHost(database, api);
    }

    public Task<HttpClient> EditorAsync(string user = "eve") => Api.CreateClientAsync(user, StudioRoles.Editor);

    public Task<HttpClient> ViewerAsync(string user = "vic") => Api.CreateClientAsync(user, StudioRoles.Viewer);

    public static string NewSet(string id, string name = "Loan eligibility", string? description = null) =>
        JsonSerializer.Serialize(new { id, name, description, contextSchema = Schema }, JsonSerializerOptions.Web);

    public static string Graph(CanvasGraph? graph = null) => Entities.Text(graph ?? Entities.Graph());

    public static async Task<HttpResponseMessage> SendAsync(
        HttpClient client, HttpMethod method, string path, string? body = null, string? ifMatch = null)
    {
        using var request = new HttpRequestMessage(method, new Uri(path, UriKind.Relative));
        if (body is not null)
        {
            request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        }

        if (ifMatch is not null)
        {
            Assert.True(request.Headers.TryAddWithoutValidation("If-Match", ifMatch));
        }

        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    public static async Task CreateSetAsync(HttpClient editor, string id, string name = "Loan eligibility")
    {
        using var response = await SendAsync(editor, HttpMethod.Post, Sets, NewSet(id, name));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    public static async Task<(JsonElement Body, string ETag)> GetDraftAsync(HttpClient client, string id)
    {
        using var response = await client.GetPathAsync($"{Sets}/{id}/draft");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.ReadJsonAsync(), response.Headers.GetValues("ETag").Single());
    }

    public async Task<IReadOnlyList<AuditEvent>> AuditAsync()
    {
        await using var context = Database.CreateContext();
        return await context.AuditEvents.OrderBy(item => item.Id).ToListAsync(TestContext.Current.CancellationToken);
    }

    public async Task PublishAsync(
        string id, int version, RuleSetVersionStatus status = RuleSetVersionStatus.Published,
        CanvasGraph? graph = null, string by = "pat", int? minutes = null)
    {
        await using var context = Database.CreateContext();
        context.Versions.Add(new RuleSetVersion
        {
            RuleSetId = id,
            Version = version,
            ContextSchema = Schema,
            EvaluationMode = EvaluationModes.ShortCircuit,
            Expression = Entities.Json("""{ "kind": "rule", "rule": "loan.has-guarantor" }"""),
            Graph = graph ?? Entities.Graph(),
            Status = status,
            Comment = $"Version {version}",
            PublishedAt = Entities.Now.AddMinutes(minutes ?? version),
            PublishedBy = by,
        });
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        await Api.DisposeAsync();
        await Database.DisposeAsync();
    }
}
