using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace RulesEngine.Api.Tests;

/// <summary>
/// Bearer tokens, signed locally. Only what would come from the tenant is replaced: its metadata, signing key and
/// issuer. The rest is the service's own configuration.
/// </summary>
public sealed class EntraTokenTests : IDisposable
{
    private const string Tenant = "11111111-1111-1111-1111-111111111111";
    private const string ClientId = "22222222-2222-2222-2222-222222222222";
    private const string Issuer = $"https://login.microsoftonline.com/{Tenant}/v2.0";
    private const string Validate = "/api/v1/rulesets/validate";

    private const string Definition = """
        { "id": "x", "version": 1, "contextSchema": "loan-application",
          "expression": { "kind": "rule", "rule": "loan.has-guarantor" } }
        """;

    private static readonly string[] StudioRole = ["RulesEngine.Studio"];
    private static readonly string[] OtherRole = ["Something.Else"];
    private readonly RSA _rsa = RSA.Create(2048);

    [Theory]
    [InlineData("Production")]
    [InlineData("Development")]
    public async Task A_token_with_the_studio_role_is_accepted(string environment)
    {
        var header = "Bearer " + Token(new() { ["roles"] = StudioRole });

        var evaluation = await SendAsync(
            environment, Requests.Evaluations, Requests.Inline(Requests.Guarantor), header);
        var validation = await SendAsync(environment, Validate, Definition, header);

        Assert.True(evaluation.Status == HttpStatusCode.OK, evaluation.Text);
        Assert.True(validation.Status == HttpStatusCode.OK, validation.Text);
    }

    [Fact]
    public async Task A_token_with_another_role_is_forbidden()
    {
        var header = "Bearer " + Token(new() { ["roles"] = OtherRole });

        var response = await SendAsync("Production", Validate, Definition, header);

        response.AssertProblem(HttpStatusCode.Forbidden, "forbidden");
    }

    // A scope is not an app role.
    [Fact]
    public async Task A_delegated_token_with_a_scope_but_no_role_is_forbidden()
    {
        var header = "Bearer " + Token(new() { ["scp"] = "RulesEngine.Studio" });

        var response = await SendAsync("Production", Validate, Definition, header);

        response.AssertProblem(HttpStatusCode.Forbidden, "forbidden");
    }

    // A token with a scope was issued for a signed-in user, whose app roles must not open these operations.
    [Theory]
    [InlineData("scp", "Production")]
    [InlineData("scp", "Development")]
    [InlineData("http://schemas.microsoft.com/identity/claims/scope", "Production")]
    public async Task A_delegated_token_is_forbidden_even_with_the_role(string scopeClaim, string environment)
    {
        var header = "Bearer " + Token(new() { ["roles"] = StudioRole, [scopeClaim] = "access_as_user" });

        var evaluation = await SendAsync(
            environment, Requests.Evaluations, Requests.Inline(Requests.Guarantor), header);
        var validation = await SendAsync(environment, Validate, Definition, header);

        evaluation.AssertProblem(HttpStatusCode.Forbidden, "forbidden");
        validation.AssertProblem(HttpStatusCode.Forbidden, "forbidden");
    }

    // The framework's own configuration manager reports a failed fetch differently from one that just throws.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task An_unreachable_tenant_affects_only_the_protected_operations(bool frameworkManager)
    {
        var header = "Bearer " + Token(new() { ["roles"] = StudioRole });
        using var factory = EntraApi("Production", header);
        using var local = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.PostConfigure<JwtBearerOptions>(
                JwtBearerDefaults.AuthenticationScheme,
                options => options.ConfigurationManager = frameworkManager
                    ? new ConfigurationManager<OpenIdConnectConfiguration>(
                        "https://tenant.invalid/metadata",
                        new OpenIdConnectConfigurationRetriever(),
                        new UnreachableTenant())
                    : new UnreachableTenant())));
        using var client = Client(local, header);

        var evaluation = await PostAsync(client, Requests.Evaluations, Requests.Spec);
        using var rules = await client.GetAsync(
            new Uri("/api/v1/rules", UriKind.Relative), TestContext.Current.CancellationToken);
        using var ready = await client.GetAsync(
            new Uri("/health/ready", UriKind.Relative), TestContext.Current.CancellationToken);
        var inline = await PostAsync(client, Requests.Evaluations, Requests.Inline(Requests.Guarantor));
        var validation = await PostAsync(client, Validate, Definition);

        Assert.True(evaluation.Status == HttpStatusCode.OK, evaluation.Text);
        Assert.Equal(HttpStatusCode.OK, rules.StatusCode);
        Assert.Equal(HttpStatusCode.OK, ready.StatusCode);
        inline.AssertProblem(HttpStatusCode.Unauthorized, "unauthorized");
        validation.AssertProblem(HttpStatusCode.Unauthorized, "unauthorized");

        // A failure that reaches the service is logged by it, without the exception's message. (The framework's own
        // entry has it; IdentityModel keeps personal data out of its messages.)
        if (!frameworkManager)
        {
            Assert.Contains(factory.Logs.Entries, entry =>
                entry.Level == LogLevel.Error
                && entry.Message.Contains(nameof(InvalidOperationException), StringComparison.Ordinal));
        }

        Assert.DoesNotContain(
            factory.Logs.Entries.Where(entry => entry.Category == "RulesEngine.Api.Authentication"),
            entry => entry.Message.Contains(UnreachableTenant.Message, StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_token_with_neither_roles_nor_scopes_is_refused_without_a_server_error()
    {
        var response = await SendAsync("Production", Validate, Definition, "Bearer " + Token([]));

        response.AssertProblem(HttpStatusCode.Unauthorized, "unauthorized");
    }

    [Theory]
    [InlineData("signature")]
    [InlineData("audience")]
    [InlineData("issuer")]
    [InlineData("expired")]
    [InlineData("garbage")]
    public async Task An_invalid_token_is_unauthorized(string fault)
    {
        using var otherKey = RSA.Create(2048);
        var claims = new Dictionary<string, object> { ["roles"] = StudioRole };
        var token = fault switch
        {
            "signature" => Token(claims, key: otherKey),
            "audience" => Token(claims, audience: "another-api"),
            "issuer" => Token(claims, issuer: "https://example.test/v2.0"),
            "expired" => Token(claims, expires: DateTime.UtcNow.AddHours(-1)),
            _ => "not-a-token",
        };

        var response = await SendAsync("Production", Validate, Definition, "Bearer " + token);

        response.AssertProblem(HttpStatusCode.Unauthorized, "unauthorized");
    }

    [Theory]
    [InlineData("Production", HttpStatusCode.Unauthorized)]
    [InlineData("Development", HttpStatusCode.OK)]
    public async Task With_a_client_id_the_development_header_works_only_in_development(
        string environment, HttpStatusCode expected)
    {
        var response = await SendAsync(environment, Validate, Definition, Requests.StudioAuthorization);

        Assert.True(response.Status == expected, response.Text);
    }

    public void Dispose() => _rsa.Dispose();

    private string Token(
        Dictionary<string, object> claims,
        RSA? key = null,
        string audience = ClientId,
        string issuer = Issuer,
        DateTime? expires = null)
    {
        claims["tid"] = Tenant;

        // As in every Entra access token. It decides which audience is expected.
        claims["ver"] = "2.0";
        var end = expires ?? DateTime.UtcNow.AddMinutes(5);
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            Claims = claims,
            IssuedAt = end.AddMinutes(-10),
            NotBefore = end.AddMinutes(-10),
            Expires = end,
            SigningCredentials = new SigningCredentials(
                new RsaSecurityKey(key ?? _rsa) { CryptoProviderFactory = NoProviderCache() },
                SecurityAlgorithms.RsaSha256),
        });
    }

    // Each test has its own keys, which are disposed with it.
    private static CryptoProviderFactory NoProviderCache() => new() { CacheSignatureProviders = false };

    private static TestApi EntraApi(string environment, string authorization) =>
        new TestApi { EnvironmentName = environment, Authorization = authorization }
            .WithHostSetting("AzureAd:Instance", "https://login.microsoftonline.com/")
            .WithHostSetting("AzureAd:TenantId", Tenant)
            .WithHostSetting("AzureAd:ClientId", ClientId);

    private static HttpClient Client(WebApplicationFactory<Program> api, string authorization)
    {
        var client = api.CreateClient();
        // The derived factory does not run the original's client configuration.
        client.DefaultRequestHeaders.Remove("Authorization");
        client.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", authorization);
        return client;
    }

    private static async Task<ApiResponse> PostAsync(HttpClient client, string path, string body)
    {
        using var content = new StringContent(body, Encoding.UTF8, "application/json");

        using var response = await client.PostAsync(
            new Uri(path, UriKind.Relative), content, TestContext.Current.CancellationToken);
        return await ApiResponse.ReadAsync(response);
    }

    private async Task<ApiResponse> SendAsync(string environment, string path, string body, string authorization)
    {
        using var factory = EntraApi(environment, authorization);
        using var local = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(TrustTheLocalKey));
        using var client = Client(local, authorization);
        return await PostAsync(client, path, body);
    }

    private void TrustTheLocalKey(IServiceCollection services) =>
        services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
        {
            options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(
                new OpenIdConnectConfiguration { Issuer = Issuer });
            options.TokenValidationParameters.IssuerValidator = null;
            options.TokenValidationParameters.ValidIssuer = Issuer;
            options.TokenValidationParameters.IssuerSigningKey =
                new RsaSecurityKey(_rsa) { CryptoProviderFactory = NoProviderCache() };
        });

    /// <summary>As when the tenant's metadata cannot be fetched.</summary>
    private sealed class UnreachableTenant : IConfigurationManager<OpenIdConnectConfiguration>, IDocumentRetriever
    {
        public const string Message = "SECRET-OUTAGE";

        public Task<OpenIdConnectConfiguration> GetConfigurationAsync(CancellationToken cancel) =>
            throw new InvalidOperationException(Message);

        public Task<string> GetDocumentAsync(string address, CancellationToken cancel) =>
            throw new IOException(Message);

        public void RequestRefresh()
        {
        }
    }
}
