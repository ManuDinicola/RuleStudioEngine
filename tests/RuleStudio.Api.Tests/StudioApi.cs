using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using RuleStudio.Api.Tests.Persistence;

namespace RuleStudio.Api.Tests;

/// <summary>
/// The Studio host in a test server. By default the environment is Development, so callers sign in with DevAuth: each
/// client says who it is with the <c>X-Dev-User</c> and <c>X-Dev-Roles</c> headers.
/// </summary>
internal sealed class StudioApi : WebApplicationFactory<Program>
{
    /// <summary>A database nobody listens on: the host starts, and only what touches the database fails.</summary>
    public const string UnreachableDatabase =
        "Host=127.0.0.1;Port=1;Database=none;Username=rules_studio;Password=none;Timeout=2;Pooling=false";

    /// <summary>Microsoft Entra settings for a single tenant; the instance is never reached.</summary>
    public static readonly IReadOnlyDictionary<string, string> Entra = new Dictionary<string, string>
    {
        ["AzureAd:Instance"] = "https://login.invalid/",
        ["AzureAd:TenantId"] = "11111111-2222-3333-4444-555555555555",
        ["AzureAd:ClientId"] = "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee",
    };

    private readonly Dictionary<string, string> _settings = new()
    {
        ["ConnectionStrings:RuleStudio"] = UnreachableDatabase,

        // Never reached: a test that calls the engine replaces the client's handler.
        ["RuleStudio:Engine:BaseUrl"] = "https://engine.invalid/",
        ["RuleStudio:Engine:Scope"] = "api://engine.invalid/.default",
    };

    private readonly List<Action<IServiceCollection>> _services = [];

    /// <summary>The host environment. Null keeps the test host's default, Development.</summary>
    public string? EnvironmentName { get; init; }

    /// <summary>The folder the SPA is served from. Null keeps the project's <c>wwwroot</c>.</summary>
    public string? WebRoot { get; init; }

    public StudioApi WithSetting(string key, string value)
    {
        _settings[key] = value;
        return this;
    }

    public StudioApi WithSettings(IReadOnlyDictionary<string, string> settings)
    {
        foreach (var (key, value) in settings)
        {
            _settings[key] = value;
        }

        return this;
    }

    /// <summary>Studio connects to the test's database as <c>rules_studio</c>.</summary>
    public StudioApi WithDatabase(StudioDatabase database) =>
        WithSetting("ConnectionStrings:RuleStudio", database.ConnectionString(StudioDatabase.Studio));

    /// <summary>Replaces services after the host registered its own.</summary>
    public StudioApi WithServices(Action<IServiceCollection> configure)
    {
        _services.Add(configure);
        return this;
    }

    /// <summary>
    /// A client signed in as the user with the roles, ready for every call: it fetched <c>GET /api/v1/me</c>, keeps
    /// the antiforgery cookie, and sends the token in <c>X-XSRF-TOKEN</c>. A user without any Studio role gets no
    /// token (<c>/me</c> answers 403), which does not matter: every API call answers 403 before checking it.
    /// </summary>
    public async Task<HttpClient> CreateClientAsync(string user, params string[] roles)
    {
        var client = CreateClientWithoutToken(user, roles);
        using var response = await client.GetAsync(
            new Uri("/api/v1/me", UriKind.Relative), TestContext.Current.CancellationToken);
        if (response.IsSuccessStatusCode)
        {
            var me = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
            client.DefaultRequestHeaders.TryAddWithoutValidation("X-XSRF-TOKEN", me.GetProperty("antiforgeryToken").GetString());
        }

        return client;
    }

    /// <summary>A client signed in as the user with the roles, which sends no antiforgery token.</summary>
    public HttpClient CreateClientWithoutToken(string user, params string[] roles)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.TryAddWithoutValidation("X-Dev-User", user);
        client.DefaultRequestHeaders.TryAddWithoutValidation("X-Dev-Roles", string.Join(',', roles));
        return client;
    }

    /// <summary>A client nobody is signed in with: DevAuth treats a blank user name as no user.</summary>
    public HttpClient CreateAnonymousClient()
    {
        var client = CreateClient();

        // The test server drops a header with an empty value.
        client.DefaultRequestHeaders.TryAddWithoutValidation("X-Dev-User", " ");
        return client;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        if (EnvironmentName is not null)
        {
            builder.UseEnvironment(EnvironmentName);
        }

        if (WebRoot is not null)
        {
            builder.UseWebRoot(WebRoot);

            // In Development the SDK's static web assets manifest lays the project's wwwroot (a built SPA, when there
            // is one) over the web root. A manifest that does not exist turns that off.
            builder.UseSetting(WebHostDefaults.StaticWebAssetsKey, Path.Combine(WebRoot, "no-static-web-assets"));
        }

        foreach (var (key, value) in _settings)
        {
            builder.UseSetting(key, value);
        }

        builder.ConfigureTestServices(services =>
        {
            foreach (var configure in _services)
            {
                configure(services);
            }
        });
    }
}
