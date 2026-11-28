using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using RuleStudio.Api.Auth;

namespace RuleStudio.Api.Tests.Auth;

/// <summary>Microsoft Entra ID sign-in (OpenID Connect and a cookie), in Production. No tenant is ever reached.</summary>
public sealed class EntraTests
{
    private static readonly Uri Https = new("https://studio.test/");

    [Fact]
    public async Task Outside_Development_the_host_does_not_start_without_Entra_settings()
    {
        await using var api = new StudioApi { EnvironmentName = "Production" };

        var failure = Assert.ThrowsAny<Exception>(() => api.Services);

        Assert.Contains("AzureAd", Describe(failure), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("common")]
    [InlineData("organizations")]
    [InlineData("consumers")]
    [InlineData("")]
    [InlineData("not a tenant")]
    public async Task A_tenant_shared_by_many_organisations_stops_startup(string tenant)
    {
        await using var api = new StudioApi { EnvironmentName = "Production" }
            .WithSettings(StudioApi.Entra)
            .WithSetting("AzureAd:TenantId", tenant);

        var failure = Assert.ThrowsAny<Exception>(() => api.Services);

        Assert.Contains("AzureAd:TenantId", Describe(failure), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("11111111-2222-3333-4444-555555555555")]
    [InlineData("contoso.onmicrosoft.com")]
    public async Task One_tenant_by_id_or_domain_starts(string tenant)
    {
        await using var api = new StudioApi { EnvironmentName = "Production" }
            .WithSettings(StudioApi.Entra)
            .WithSetting("AzureAd:TenantId", tenant);

        Assert.NotNull(api.Services);
    }

    [Fact]
    public async Task The_sign_in_cookie_is_http_only_secure_and_strict()
    {
        await using var api = EntraApi();

        var cookie = CookieOptions(api).Cookie;

        Assert.True(cookie.HttpOnly);
        Assert.Equal(CookieSecurePolicy.Always, cookie.SecurePolicy);
        Assert.Equal(SameSiteMode.Strict, cookie.SameSite);
    }

    [Fact]
    public async Task Entra_signs_in_with_OpenID_Connect_and_keeps_the_user_in_the_cookie()
    {
        await using var api = EntraApi();
        var options = api.Services.GetRequiredService<IOptions<AuthenticationOptions>>().Value;
        var schemes = await api.Services.GetRequiredService<IAuthenticationSchemeProvider>().GetAllSchemesAsync();

        Assert.Equal(CookieAuthenticationDefaults.AuthenticationScheme, options.DefaultAuthenticateScheme
            ?? options.DefaultScheme);
        Assert.Equal(OpenIdConnectDefaults.AuthenticationScheme, options.DefaultChallengeScheme);
        Assert.Equal(
            [CookieAuthenticationDefaults.AuthenticationScheme, OpenIdConnectDefaults.AuthenticationScheme],
            schemes.Select(scheme => scheme.Name).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task An_API_call_without_the_cookie_gets_401_and_no_redirect()
    {
        await using var api = EntraApi();
        using var client = Client(api);

        using var response = await client.GetPathAsync("/api/v1/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Null(response.Headers.Location);
        Assert.Equal("unauthorized", await response.ReadProblemTypeAsync());
    }

    [Fact]
    public async Task A_signed_in_user_without_a_role_gets_403_and_no_redirect()
    {
        await using var api = EntraApi();
        using var client = Client(api, SignedIn(api, "ann@contoso.test"));

        using var response = await client.GetPathAsync("/api/v1/me");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Null(response.Headers.Location);
        Assert.Equal("forbidden", await response.ReadProblemTypeAsync());
    }

    [Fact]
    public async Task The_app_roles_of_the_token_decide_what_the_user_can_do()
    {
        await using var api = EntraApi();
        using var client = Client(api, SignedIn(api, "ann@contoso.test", StudioRoles.Editor));

        using var response = await client.GetPathAsync("/api/v1/me");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var me = await response.ReadJsonAsync();
        Assert.Equal("ann@contoso.test", me.GetProperty("name").GetString());
        Assert.True(me.GetProperty("canEdit").GetBoolean());
        Assert.False(me.GetProperty("canPublish").GetBoolean());
        Assert.True(me.GetProperty("fourEyes").GetBoolean());
    }

    [Fact]
    public async Task The_antiforgery_cookie_is_http_only_secure_and_strict()
    {
        await using var api = EntraApi();
        using var client = Client(api, SignedIn(api, "ann@contoso.test", StudioRoles.Viewer));

        using var response = await client.GetPathAsync("/api/v1/me");

        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"));
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Login_sends_the_browser_to_Entra()
    {
        await using var api = EntraApi(withMetadata: true);
        using var client = Client(api);

        using var response = await client.GetPathAsync("/auth/login?returnUrl=/rule-sets");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("https://login.invalid/authorize?", response.Headers.Location!.AbsoluteUri, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Logout_signs_out_of_the_cookie_and_Entra()
    {
        await using var api = EntraApi(withMetadata: true);
        using var client = Client(api, SignedIn(api, "ann@contoso.test", StudioRoles.Viewer));

        using var response = await client.GetPathAsync("/auth/logout");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("https://login.invalid/logout?", response.Headers.Location!.AbsoluteUri, StringComparison.Ordinal);
        Assert.Contains(
            response.Headers.GetValues("Set-Cookie"),
            cookie => cookie.StartsWith(CookieOptions(api).Cookie.Name + "=;", StringComparison.Ordinal));
    }

    // Entra's metadata cannot be fetched ("login.invalid"). Only signing in needs it.
    [Theory]
    [InlineData("/health/live", HttpStatusCode.OK)]
    [InlineData("/openapi/v1.json", HttpStatusCode.OK)]
    [InlineData("/api/v1/me", HttpStatusCode.Forbidden)]
    public async Task Requests_that_do_not_sign_in_do_not_need_Entra(string path, HttpStatusCode status)
    {
        await using var api = EntraApi();
        using var client = Client(api, SignedIn(api, "ann@contoso.test"));

        using var response = await client.GetPathAsync(path);

        Assert.Equal(status, response.StatusCode);
    }

    [Fact]
    public async Task Requests_that_do_not_sign_in_do_not_need_Entra_when_anonymous()
    {
        await using var api = EntraApi();
        using var client = Client(api);

        using var live = await client.GetPathAsync("/health/live");
        using var me = await client.GetPathAsync("/api/v1/me");

        Assert.Equal(HttpStatusCode.OK, live.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
    }

    private static StudioApi EntraApi(bool withMetadata = false)
    {
        var api = new StudioApi { EnvironmentName = "Production" }.WithSettings(StudioApi.Entra);
        if (withMetadata)
        {
            var metadata = new OpenIdConnectConfiguration
            {
                AuthorizationEndpoint = "https://login.invalid/authorize",
                EndSessionEndpoint = "https://login.invalid/logout",
                Issuer = "https://login.invalid/11111111-2222-3333-4444-555555555555/v2.0",
            };
            api.WithServices(services => services.PostConfigure<OpenIdConnectOptions>(
                OpenIdConnectDefaults.AuthenticationScheme,
                options =>
                {
                    options.Configuration = metadata;
                    options.ConfigurationManager =
                        new StaticConfigurationManager<OpenIdConnectConfiguration>(metadata);
                }));
        }

        return api;
    }

    private static CookieAuthenticationOptions CookieOptions(StudioApi api) =>
        api.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(CookieAuthenticationDefaults.AuthenticationScheme);

    /// <summary>The sign-in cookie Studio itself would write for a user Entra signed in with these app roles.</summary>
    private static string SignedIn(StudioApi api, string user, params string[] roles)
    {
        var options = CookieOptions(api);
        var identity = new ClaimsIdentity(
            [new Claim("preferred_username", user), .. roles.Select(role => new Claim("roles", role))],
            "AuthenticationTypes.Federation",
            "preferred_username",
            "roles");
        var ticket = new AuthenticationTicket(
            new ClaimsPrincipal(identity), CookieAuthenticationDefaults.AuthenticationScheme);
        return $"{options.Cookie.Name}={options.TicketDataFormat.Protect(ticket)}";
    }

    private static HttpClient Client(StudioApi api, string? cookie = null)
    {
        var client = api.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = Https,
            AllowAutoRedirect = false,
            HandleCookies = false,
        });
        if (cookie is not null)
        {
            client.DefaultRequestHeaders.TryAddWithoutValidation("Cookie", cookie);
        }

        return client;
    }

    private static string Describe(Exception exception)
    {
        var text = "";
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            text += current.Message + Environment.NewLine;
        }

        return text;
    }
}
