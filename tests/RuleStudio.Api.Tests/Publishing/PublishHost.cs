using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using RuleStudio.Api.Auth;
using RuleStudio.Api.Tests.Engine;
using RuleStudio.Api.Tests.Persistence;
using RuleStudio.Domain;
using RuleStudio.Infrastructure.Persistence;
using RulesEngine.Application.Ports.Driven;
using static RuleStudio.Api.Tests.RuleSets.RuleSetHost;
using static RuleStudio.Api.Tests.Validation.CheckFixtures;

namespace RuleStudio.Api.Tests.Publishing;

/// <summary>
/// A Studio and the real engine on the same database: the engine reads its rule sets from it, with its own role, and
/// checks and evaluates what Studio sends.
/// </summary>
internal sealed class PublishHost : IAsyncDisposable
{
    public const string PublishPath = $"{SetPath}/publish";
    public const string ArchivePath = $"{SetPath}/archive";
    public const string DraftPath = $"{SetPath}/draft";
    public const string Comment = "Ready for production";

    public const string Guaranteed = """
        { "applicant": { "age": 34, "countryCode": "FR", "isBlacklisted": false }, "amount": 1, "hasGuarantor": true }
        """;

    private readonly EngineInMemory _engine;
    private readonly bool _ownsDatabase;

    private PublishHost(StudioDatabase database, EngineInMemory engine, bool ownsDatabase)
    {
        Database = database;
        _engine = engine;
        _ownsDatabase = ownsDatabase;
    }

    public StudioDatabase Database { get; }

    public StudioApi Api => _engine.Studio;

    public List<string> EngineRequests => _engine.Requests;

    /// <summary>A host whose database holds the rule set <c>loan</c> with an empty draft, unless asked otherwise.</summary>
    public static async Task<PublishHost> CreateAsync(
        StudioDatabaseServer server,
        Action<IServiceCollection>? configure = null,
        IReadOnlyDictionary<string, string>? settings = null,
        bool empty = false)
    {
        var host = Over(await server.CreateDatabaseAsync(), ownsDatabase: true, configure, settings);
        if (!empty)
        {
            using var editor = await host.EditorAsync();
            await CreateSetAsync(editor, Set);
        }

        return host;
    }

    /// <summary>Another Studio and engine on this database; the engine does not have the removed code rule.</summary>
    public PublishHost WithoutRule(string removedRule) =>
        Over(Database, ownsDatabase: false, null, null, removedRule);

    public static Action<IServiceCollection> Intercept(params IInterceptor[] interceptors) =>
        services => services.ConfigureDbContext<RuleStudioDbContext>(options => options.AddInterceptors(interceptors));

    public HttpClient CreateEngineClient() => _engine.CreateEngineClient();

    public Task<HttpClient> ViewerAsync(string user = "vic") => Api.CreateClientAsync(user, StudioRoles.Viewer);

    public Task<HttpClient> EditorAsync(string user = "eve") => Api.CreateClientAsync(user, StudioRoles.Editor);

    public Task<HttpClient> PublisherAsync(string user = "pat") => Api.CreateClientAsync(user, StudioRoles.Publisher);

    public static string PublishBody(string? etag, string? comment = Comment) =>
        JsonSerializer.Serialize(new { draftEtag = etag, comment });

    public static string RetireBody(string? comment = "Wrong threshold") => JsonSerializer.Serialize(new { comment });

    public static string VersionPath(int version) => $"{SetPath}/versions/{version}";

    /// <summary>Saves the graph as the draft and gives its entity tag.</summary>
    public static async Task<string> SaveAsync(HttpClient editor, CanvasGraph graph)
    {
        var (_, etag) = await GetDraftAsync(editor, Set);
        using var response = await SendAsync(editor, HttpMethod.Put, DraftPath, Graph(graph), etag);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return response.Headers.GetValues("ETag").Single();
    }

    /// <summary>A draft that can be published: by default one rule, with a test case it passes.</summary>
    public static async Task<string> PublishableAsync(HttpClient editor, CanvasGraph? graph = null)
    {
        var etag = await SaveAsync(editor, graph ?? Single());
        await CreateCaseAsync(editor, "guaranteed", Guaranteed);
        return etag;
    }

    public static Task<HttpResponseMessage> PublishAsync(
        HttpClient publisher, string? etag, string? comment = Comment) =>
        SendAsync(publisher, HttpMethod.Post, PublishPath, PublishBody(etag, comment));

    /// <summary>Saves the graph and publishes it; gives the new version number.</summary>
    public static async Task<int> PublishGraphAsync(HttpClient editor, HttpClient publisher, CanvasGraph graph)
    {
        using var response = await PublishAsync(publisher, await SaveAsync(editor, graph));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.ReadJsonAsync()).GetProperty("version").GetInt32();
    }

    /// <summary>Checks the status and the problem type, and gives the body, which can be read only once.</summary>
    public static async Task<JsonElement> AssertProblemAsync(
        HttpResponseMessage response, HttpStatusCode status, string type)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = await response.ReadJsonAsync();
        Assert.Equal(type, body.GetProperty("type").GetString());
        return body;
    }

    /// <summary>The stored versions as <c>version|status</c>.</summary>
    public Task<IReadOnlyList<string>> VersionsAsync() =>
        Database.QueryAsync("select version, status from rules.rule_set_version order by version");

    public async Task<int> CountAsync(string table) => int.Parse(
        (await Database.QueryAsync($"select count(*) from rules.{table}"))[0], CultureInfo.InvariantCulture);

    public async Task<IReadOnlyList<AuditEvent>> AuditAsync(AuditAction action)
    {
        await using var context = Database.CreateContext();
        return await context.AuditEvents
            .Where(item => item.Action == action)
            .OrderBy(item => item.Id)
            .ToListAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>Returns once a statement on this database waits for a lock.</summary>
    public async Task WaitForBlockedStatementAsync()
    {
        var started = Stopwatch.StartNew();
        while ((await Database.QueryAsync(
            "select count(*) from pg_stat_activity "
            + "where datname = current_database() and wait_event_type = 'Lock'"))[0] == "0")
        {
            Assert.True(started.Elapsed < TimeSpan.FromSeconds(20), "No statement waits for a lock.");
            await Task.Delay(20, TestContext.Current.CancellationToken);
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _engine.DisposeAsync();
        if (_ownsDatabase)
        {
            await Database.DisposeAsync();
        }
    }

    private static PublishHost Over(
        StudioDatabase database,
        bool ownsDatabase,
        Action<IServiceCollection>? configure,
        IReadOnlyDictionary<string, string>? settings,
        string? removedRule = null)
    {
        var engine = new EngineInMemory(configureEngine: builder =>
        {
            builder.UseSetting("RulesEngine:RuleSetSource", "Postgres");
            builder.UseSetting("ConnectionStrings:RulesEngine", database.ConnectionString(StudioDatabase.Engine));
            if (removedRule is not null)
            {
                builder.ConfigureTestServices(services => Remove(services, removedRule));
            }
        });
        engine.Studio.WithDatabase(database);
        if (settings is not null)
        {
            engine.Studio.WithSettings(settings);
        }

        if (configure is not null)
        {
            engine.Studio.WithServices(configure);
        }

        return new PublishHost(database, engine, ownsDatabase);
    }

    private static void Remove(IServiceCollection services, string ruleId)
    {
        var real = services.Single(service => service.ServiceType == typeof(IRuleRegistry));
        services.Remove(real);
        services.AddSingleton<IRuleRegistry>(provider =>
            new RemovedRuleRegistry((IRuleRegistry)real.ImplementationFactory!(provider), ruleId));
    }
}
