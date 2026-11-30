using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Identity.Abstractions;
using RuleStudio.Api.Auth;
using RuleStudio.Api.Tests.Auth;
using RuleStudio.Application.Engine;
using RuleStudio.Application.Ports;

namespace RuleStudio.Api.Tests.Engine;

/// <summary>How Studio signs in to the engine, and that neither the token nor a context leaves Studio.</summary>
public sealed class EngineAuthTests
{
    private const string CodeRules = "/api/v1/catalog/code-rules";
    private const string Token = "engine-token-8d1f";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task In_Development_the_engine_gets_the_development_header()
    {
        var stub = StubEngine.Answering(HttpStatusCode.OK, "[]");
        await using var api = new StudioApi().WithEngine(stub);

        await api.EngineClient().GetCodeRulesAsync(Ct);

        Assert.Equal(["DevAuth RulesEngine.Studio"], stub.Authorizations);
    }

    [Fact]
    public async Task Otherwise_the_engine_gets_an_app_token_for_the_configured_scope()
    {
        var stub = StubEngine.Answering(HttpStatusCode.OK, "[]");
        var tokens = new FakeTokens(Token);
        await using var api = WithTokens(new StudioApi(), tokens).WithEngine(stub);

        await api.EngineClient().GetCodeRulesAsync(Ct);

        Assert.Equal([$"Bearer {Token}"], stub.Authorizations);
        Assert.Equal([("api://engine.invalid/.default", "OpenIdConnect")], tokens.Asked);
    }

    [Theory]
    [InlineData(200, "[]")]
    [InlineData(200, "echo")]
    [InlineData(401, "echo")]
    [InlineData(500, "echo")]
    public async Task The_token_never_appears_in_a_response_or_a_log(int status, string body)
    {
        var logs = new CapturingLoggerProvider();
        // An engine, or a proxy, that repeats the header it was sent.
        var stub = new StubEngine((request, _) =>
        {
            var sent = string.Join(',', request.Headers.GetValues("Authorization"));
            var response = StubEngine.Response((HttpStatusCode)status, body == "echo" ? sent : body);
            response.Headers.TryAddWithoutValidation("X-Echo", sent);
            return Task.FromResult(response);
        });
        await using var api = WithTokens(new StudioApi { EnvironmentName = "Production" }, new FakeTokens(Token))
            .WithEngine(stub)
            .WithServices(services => services.AddSingleton<ICodeRuleUsage>(new FixedUsage([])))
            .WithServices(services => services.AddLogging(logging => logging
                .AddProvider(logs)
                .AddFilter<CapturingLoggerProvider>((string?)null, LogLevel.Trace)));
        using var client = SignedIn(api);

        foreach (var path in new[] { CodeRules, "/api/v1/catalog/context-schemas" })
        {
            using var response = await client.GetPathAsync(path);

            Assert.Equal(body == "[]" ? HttpStatusCode.OK : HttpStatusCode.BadGateway, response.StatusCode);
            Assert.DoesNotContain(Token, await response.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
            Assert.DoesNotContain(Token, $"{response.Headers}{response.Content.Headers}", StringComparison.Ordinal);
        }

        Assert.Contains($"Bearer {Token}", stub.Authorizations);
        Assert.NotEmpty(logs.Entries);
        Assert.DoesNotContain(logs.Entries, entry => entry.Contains(Token, StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_token_that_cannot_be_acquired_is_engine_unavailable_and_its_message_is_not_logged()
    {
        var logs = new CapturingLoggerProvider();
        var stub = StubEngine.Answering(HttpStatusCode.OK, "[]");
        await using var api = WithTokens(new StudioApi { EnvironmentName = "Production" }, new FakeTokens(null))
            .WithEngine(stub)
            .WithServices(services => services.AddLogging(logging => logging.AddProvider(logs)));
        using var client = SignedIn(api);

        using var response = await client.GetPathAsync(CodeRules);

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Equal("engine-unavailable", await response.ReadProblemTypeAsync());
        Assert.Empty(stub.Authorizations);
        Assert.Contains(logs.Entries, entry => entry.Contains("No token", StringComparison.Ordinal));
        Assert.DoesNotContain(logs.Entries, entry => entry.Contains("secret details", StringComparison.Ordinal));
    }

    // The real Microsoft.Identity.Web and MSAL, with only the calls to Entra answered by the test.
    [Fact]
    public async Task Without_a_fake_the_token_comes_from_Entra_with_the_AzureAd_app_registration()
    {
        var entra = new FakeEntra(Token);
        var stub = StubEngine.Answering(HttpStatusCode.OK, "[]");
        await using var api = RealTokens(entra).WithEngine(stub);
        var client = api.EngineClient();

        await client.GetCodeRulesAsync(Ct);
        await client.GetContextSchemasAsync(Ct);

        Assert.Equal([$"Bearer {Token}", $"Bearer {Token}"], stub.Authorizations);
        // One token request: it is cached.
        var (url, body) = Assert.Single(
            entra.Requests, request => request.Url.Contains("/oauth2/v2.0/token", StringComparison.Ordinal));
        Assert.StartsWith("https://login.invalid/11111111-2222-3333-4444-555555555555/", url, StringComparison.Ordinal);
        Assert.Contains("grant_type=client_credentials", body, StringComparison.Ordinal);
        Assert.Contains("client_id=aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee", body, StringComparison.Ordinal);
        Assert.Contains("api%3A%2F%2Fengine.invalid%2F.default", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_token_Entra_refuses_is_engine_unavailable()
    {
        var stub = StubEngine.Answering(HttpStatusCode.OK, "[]");
        await using var api = RealTokens(new FakeEntra(null)).WithEngine(stub);
        var client = api.EngineClient();

        await Assert.ThrowsAsync<EngineUnavailableException>(() => client.GetCodeRulesAsync(Ct));

        Assert.Empty(stub.Authorizations);
    }

    [Fact]
    public async Task A_context_is_never_logged_nor_put_in_a_failure()
    {
        const string marker = "context-marker-51c2";
        var logs = new CapturingLoggerProvider();
        await using var api = new StudioApi()
            .WithEngine(StubEngine.Answering(HttpStatusCode.InternalServerError, marker, "text/plain"))
            .WithServices(services => services.AddLogging(logging => logging
                .AddProvider(logs)
                .AddFilter<CapturingLoggerProvider>((string?)null, LogLevel.Trace)));
        var client = api.EngineClient();
        var context = JsonSerializer.SerializeToElement(new { name = marker });

        var failure = await Assert.ThrowsAsync<EngineUnavailableException>(
            () => client.EvaluateAsync("loan-application", JsonNode.Parse("{}")!, context, Ct));

        Assert.DoesNotContain(marker, failure.ToString(), StringComparison.Ordinal);
        Assert.NotEmpty(logs.Entries);
        Assert.DoesNotContain(logs.Entries, entry => entry.Contains(marker, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("Development", "RuleStudio:Engine:BaseUrl", "")]
    [InlineData("Development", "RuleStudio:Engine:BaseUrl", "engine")]
    [InlineData("Development", "RuleStudio:Engine:BaseUrl", "ftp://engine")]
    [InlineData("Development", "RuleStudio:Engine:TimeoutSeconds", "0")]
    [InlineData("Development", "RuleStudio:Engine:TimeoutSeconds", "601")]
    [InlineData("Production", "RuleStudio:Engine:DevAuth", "true")]
    [InlineData("Production", "RuleStudio:Engine:Scope", "")]
    [InlineData("Production", "RuleStudio:Engine:BaseUrl", "http://engine.invalid")]
    public async Task Settings_that_cannot_work_stop_startup(string environment, string key, string value)
    {
        await using var api = new StudioApi { EnvironmentName = environment }
            .WithSettings(StudioApi.Entra)
            .WithSetting(key, value);

        var failure = Assert.ThrowsAny<Exception>(() => api.Services);

        Assert.Contains(key, failure.Message, StringComparison.Ordinal);
    }

    // Development sign-in has no Entra app registration that could ask for a token.
    [Fact]
    public async Task An_app_token_needs_an_Entra_client()
    {
        await using var api = new StudioApi().WithSetting("RuleStudio:Engine:DevAuth", "false");

        var failure = Assert.ThrowsAny<Exception>(() => api.Services);

        Assert.Contains("AzureAd:ClientId", failure.Message, StringComparison.Ordinal);
    }

    private static StudioApi WithTokens(StudioApi api, FakeTokens tokens) => api
        .WithSetting("RuleStudio:Engine:DevAuth", "false")
        .WithSettings(StudioApi.Entra)
        .WithServices(services => services.AddSingleton<IAuthorizationHeaderProvider>(tokens));

    // MSAL sends its requests through the client factory: every client but the engine's goes to the fake.
    private static StudioApi RealTokens(FakeEntra entra) => new StudioApi()
        .WithSetting("RuleStudio:Engine:DevAuth", "false")
        .WithSettings(StudioApi.Entra)
        .WithSetting("AzureAd:ClientCredentials:0:SourceType", "ClientSecret")
        .WithSetting("AzureAd:ClientCredentials:0:ClientSecret", "not-a-real-secret")
        .WithServices(services => services.ConfigureHttpClientDefaults(
            client => client.ConfigurePrimaryHttpMessageHandler(() => entra)));

    // A client with the cookie Studio writes after an Entra sign-in.
    private static HttpClient SignedIn(StudioApi api)
    {
        var client = api.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false,
            HandleCookies = false,
        });
        client.DefaultRequestHeaders.TryAddWithoutValidation(
            "Cookie", EntraCookie.For(api, "ann@contoso.test", StudioRoles.Viewer));
        return client;
    }
}
