using System.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using RuleStudio.Api.Auth;
using RuleStudio.Api.Tests.Auth;
using RuleStudio.Application;
using RuleStudio.Application.Ports;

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

    // The exception handler clears the response's headers before writing the problem.
    [Theory]
    [InlineData(StatusCodes.Status400BadRequest)]
    [InlineData(StatusCodes.Status413PayloadTooLarge)]
    [InlineData(StatusCodes.Status500InternalServerError)]
    public async Task Outside_Development_HTTPS_error_responses_carry_HSTS(int status)
    {
        await using var api = new StudioApi { EnvironmentName = "Production", WebRoot = _spa.Path }
            .WithSettings(StudioApi.Entra)
            .WithServices(services => services.AddScoped<ICurrentUser>(_ => new ThrowingUser(() =>
                status == StatusCodes.Status500InternalServerError
                    ? new InvalidOperationException()
                    : new BadHttpRequestException("unreadable", status))));
        using var client = api.CreateClient(
            new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://studio.test/") });
        client.DefaultRequestHeaders.TryAddWithoutValidation(
            "Cookie", EntraCookie.For(api, "ann@contoso.test", StudioRoles.Viewer));

        using var response = await client.GetPathAsync("/api/v1/me");

        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal(
            "max-age=31536000; includeSubDomains",
            Assert.Single(response.Headers.GetValues("Strict-Transport-Security")));
    }

    [Theory]
    [InlineData("https://localhost/")]
    [InlineData("https://127.0.0.1/")]
    [InlineData("https://[::1]/")]
    [InlineData("http://studio.test/")]
    public async Task Localhost_and_plain_HTTP_get_no_HSTS(string address)
    {
        await using var api = new StudioApi { EnvironmentName = "Production", WebRoot = _spa.Path }
            .WithSettings(StudioApi.Entra);
        using var client = api.CreateClient(
            new WebApplicationFactoryClientOptions { BaseAddress = new Uri(address) });

        using var response = await client.GetPathAsync("/");

        Assert.False(response.Headers.Contains("Strict-Transport-Security"));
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
