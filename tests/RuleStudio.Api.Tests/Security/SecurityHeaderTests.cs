using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using RuleStudio.Api.Auth;

namespace RuleStudio.Api.Tests.Security;

public sealed class SecurityHeaderTests : IDisposable
{
    private readonly SpaFolder _spa = new();

    public static TheoryData<string> Paths => ["/", "/assets/app.js", "/api/v1/me", "/health/live", "/nothing.png"];

    [Theory]
    [MemberData(nameof(Paths))]
    public async Task Every_response_carries_the_security_headers(string path)
    {
        await using var api = new StudioApi { WebRoot = _spa.Path };
        using var client = api.CreateClientWithoutToken("ann", StudioRoles.Viewer);

        using var response = await client.GetPathAsync(path);

        Assert.Equal(
            "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob:; "
            + "font-src 'self' data:; connect-src 'self'; worker-src 'self' blob:; object-src 'none'; "
            + "base-uri 'self'; form-action 'self'; frame-ancestors 'none'",
            Assert.Single(response.Headers.GetValues("Content-Security-Policy")));
        Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
        Assert.Equal("no-referrer", Assert.Single(response.Headers.GetValues("Referrer-Policy")));
    }

    [Fact]
    public async Task The_policy_allows_no_inline_or_evaluated_script()
    {
        await using var api = new StudioApi { WebRoot = _spa.Path };
        using var client = api.CreateClient();

        using var response = await client.GetPathAsync("/");

        var policy = Assert.Single(response.Headers.GetValues("Content-Security-Policy"));
        var scripts = policy.Split(';', StringSplitOptions.TrimEntries).Single(item => item.StartsWith("script-src", StringComparison.Ordinal));
        Assert.Equal("script-src 'self'", scripts);
        Assert.DoesNotContain("unsafe-eval", policy, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Outside_Development_HTTPS_responses_carry_HSTS()
    {
        await using var api = new StudioApi { EnvironmentName = "Production", WebRoot = _spa.Path }
            .WithSettings(StudioApi.Entra);
        using var client = api.CreateClient(
            new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://studio.test/") });

        using var response = await client.GetPathAsync("/");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            "max-age=31536000; includeSubDomains",
            Assert.Single(response.Headers.GetValues("Strict-Transport-Security")));
    }

    [Fact]
    public async Task Development_sends_no_HSTS()
    {
        await using var api = new StudioApi { WebRoot = _spa.Path };
        using var client = api.CreateClient(
            new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://studio.test/") });

        using var response = await client.GetPathAsync("/");

        Assert.False(response.Headers.Contains("Strict-Transport-Security"));
    }

    public void Dispose() => _spa.Dispose();
}
