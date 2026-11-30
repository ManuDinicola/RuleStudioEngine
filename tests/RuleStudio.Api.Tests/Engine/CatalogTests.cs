using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using RuleStudio.Api.Auth;
using RuleStudio.Application.Engine;
using RuleStudio.Application.Ports;

namespace RuleStudio.Api.Tests.Engine;

public sealed class CatalogTests
{
    private const string CodeRules = "/api/v1/catalog/code-rules";
    private const string ContextSchemas = "/api/v1/catalog/context-schemas";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Code_rules_come_from_the_engine_with_a_usage_count()
    {
        await using var engine = new EngineInMemory();
        using var viewer = await engine.Studio.CreateClientAsync("ann", StudioRoles.Viewer);

        using var response = await viewer.GetPathAsync(CodeRules);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var rules = (await response.ReadJsonAsync()).EnumerateArray().ToList();
        var country = rules.Single(rule => rule.GetProperty("id").GetString() == "applicant.country-in");
        Assert.Equal("loan-application", country.GetProperty("contextSchema").GetString());
        Assert.NotEmpty(country.GetProperty("displayName").GetString()!);
        Assert.NotEmpty(country.GetProperty("description").GetString()!);
        Assert.False(country.GetProperty("deprecated").GetBoolean());
        Assert.Equal(JsonValueKind.Object, country.GetProperty("parameterSchema").ValueKind);
        Assert.All(rules, rule => Assert.Equal(0, rule.GetProperty("usedBy").GetInt32()));
    }

    [Fact]
    public async Task The_usage_query_fills_the_usage_counts()
    {
        await using var engine = new EngineInMemory();
        engine.Studio.WithServices(services => services.AddSingleton<ICodeRuleUsage>(
            new FixedUsage(new() { ["loan.has-guarantor"] = 3 })));
        using var viewer = await engine.Studio.CreateClientAsync("ann", StudioRoles.Viewer);

        using var response = await viewer.GetPathAsync(CodeRules);

        var counts = (await response.ReadJsonAsync()).EnumerateArray().ToDictionary(
            rule => rule.GetProperty("id").GetString()!, rule => rule.GetProperty("usedBy").GetInt32());
        Assert.Equal(3, counts["loan.has-guarantor"]);
        Assert.Equal(0, counts["applicant.country-in"]);
    }

    [Fact]
    public async Task Context_schemas_come_from_the_engine()
    {
        await using var engine = new EngineInMemory();
        using var viewer = await engine.Studio.CreateClientAsync("ann", StudioRoles.Viewer);

        using var response = await viewer.GetPathAsync(ContextSchemas);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var schema = (await response.ReadJsonAsync()).EnumerateArray()
            .Single(item => item.GetProperty("id").GetString() == "loan-application");
        Assert.Equal("Loan application", schema.GetProperty("name").GetString());
        Assert.True(schema.GetProperty("jsonSchema").GetProperty("properties").TryGetProperty("applicant", out _));
    }

    [Theory]
    [InlineData(CodeRules, "/api/v1/rules")]
    [InlineData(ContextSchemas, "/api/v1/context-schemas")]
    public async Task The_catalog_is_cached_for_60_seconds(string path, string enginePath)
    {
        var time = new ManualTime();
        await using var engine = new EngineInMemory(time: time);
        using var viewer = await engine.Studio.CreateClientAsync("ann", StudioRoles.Viewer);

        async Task GetAsync()
        {
            using var response = await viewer.GetPathAsync(path);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        await GetAsync();
        time.Advance(TimeSpan.FromSeconds(59));
        await GetAsync();
        Assert.Equal([enginePath], engine.Requests);

        time.Advance(TimeSpan.FromSeconds(1));
        await GetAsync();
        Assert.Equal([enginePath, enginePath], engine.Requests);
    }

    [Fact]
    public async Task A_failure_is_not_cached_and_an_expired_entry_is_not_served()
    {
        var time = new ManualTime();
        var up = false;
        var stub = new StubEngine((_, _) => Task.FromResult(up
            ? StubEngine.Response(HttpStatusCode.OK, "[]")
            : StubEngine.Response(HttpStatusCode.ServiceUnavailable, "")));
        await using var api = new StudioApi().WithEngine(stub)
            .WithServices(services => services.AddSingleton<TimeProvider>(time));
        var client = api.EngineClient();

        await Assert.ThrowsAsync<EngineUnavailableException>(() => client.GetCodeRulesAsync(Ct));
        up = true;
        Assert.Empty(await client.GetCodeRulesAsync(Ct));

        up = false;
        Assert.Empty(await client.GetCodeRulesAsync(Ct));
        time.Advance(TimeSpan.FromSeconds(61));
        await Assert.ThrowsAsync<EngineUnavailableException>(() => client.GetCodeRulesAsync(Ct));
    }

    [Theory]
    [InlineData(CodeRules)]
    [InlineData(ContextSchemas)]
    public async Task A_refused_connection_is_engine_unavailable(string path)
    {
        // Nothing listens on port 1.
        await using var api = new StudioApi().WithSetting("RuleStudio:Engine:BaseUrl", "http://127.0.0.1:1");
        using var viewer = await api.CreateClientAsync("ann", StudioRoles.Viewer);

        using var response = await viewer.GetPathAsync(path);

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Equal("engine-unavailable", await response.ReadProblemTypeAsync());
    }

    [Fact]
    public async Task A_slow_engine_is_engine_unavailable_after_the_timeout()
    {
        await using var api = new StudioApi()
            .WithSetting("RuleStudio:Engine:TimeoutSeconds", "1")
            .WithEngine(Hanging());
        using var viewer = await api.CreateClientAsync("ann", StudioRoles.Viewer);

        using var response = await viewer.GetPathAsync(CodeRules);

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Equal("engine-unavailable", await response.ReadProblemTypeAsync());
    }

    [Fact]
    public async Task A_caller_that_gives_up_is_not_an_unavailable_engine()
    {
        await using var api = new StudioApi().WithEngine(Hanging());
        var client = api.EngineClient();
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        cancel.CancelAfter(TimeSpan.FromMilliseconds(100));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.GetContextSchemasAsync(cancel.Token));
    }

    [Theory]
    [InlineData(200, "<html></html>", "text/html")]
    [InlineData(200, "null", "application/json")]
    [InlineData(200, "{}", "application/json")]
    [InlineData(200, "[{\"id\":\"a\"}]", "application/json")]
    [InlineData(200, "[null]", "application/json")]
    [InlineData(401, "", "application/json")]
    [InlineData(404, "", "application/json")]
    [InlineData(500, "{\"type\":\"internal-error\"}", "application/problem+json")]
    public async Task An_unexpected_answer_is_engine_unavailable(int status, string body, string mediaType)
    {
        await using var api = new StudioApi()
            .WithEngine(StubEngine.Answering((HttpStatusCode)status, body, mediaType));
        using var viewer = await api.CreateClientAsync("ann", StudioRoles.Viewer);

        using var response = await viewer.GetPathAsync(CodeRules);

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Equal("engine-unavailable", await response.ReadProblemTypeAsync());
    }

    [Theory]
    [InlineData(CodeRules)]
    [InlineData(ContextSchemas)]
    public async Task The_catalog_needs_a_signed_in_viewer(string path)
    {
        await using var engine = new EngineInMemory();
        using var anonymous = engine.Studio.CreateAnonymousClient();

        using var response = await anonymous.GetPathAsync(path);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(engine.Requests);
    }

    private static StubEngine Hanging() => new(async (_, ct) =>
    {
        await Task.Delay(Timeout.InfiniteTimeSpan, ct);
        throw new InvalidOperationException("Not reached.");
    });
}
