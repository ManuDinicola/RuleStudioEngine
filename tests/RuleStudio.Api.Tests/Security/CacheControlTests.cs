using System.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using RuleStudio.Api.Auth;
using RuleStudio.Application;
using RuleStudio.Application.Ports;

namespace RuleStudio.Api.Tests.Security;

/// <summary>
/// API answers can hold test contexts, which may be personal data: no browser or proxy may keep them. The SPA's files
/// stay cacheable.
/// </summary>
public sealed class CacheControlTests : IDisposable
{
    private readonly SpaFolder _spa = new();

    [Theory]
    [InlineData("/api/v1/me", "RuleStudio.Viewer", HttpStatusCode.OK)]
    [InlineData("/api/v1/me", "", HttpStatusCode.Forbidden)]
    [InlineData("/api/v1/me", null, HttpStatusCode.Unauthorized)]
    [InlineData("/api/v1/nothing", "RuleStudio.Viewer", HttpStatusCode.NotFound)]
    [InlineData("/API/V1/me", "RuleStudio.Viewer", HttpStatusCode.OK)]
    public async Task Every_API_response_is_not_stored(string path, string? role, HttpStatusCode status)
    {
        await using var api = new StudioApi { WebRoot = _spa.Path };
        using var client = role is null ? api.CreateAnonymousClient() : api.CreateClientWithoutToken("ann", role);

        using var response = await client.GetPathAsync(path);

        Assert.Equal(status, response.StatusCode);
        Assert.Equal("no-store", Assert.Single(response.Headers.GetValues("Cache-Control")));
    }

    // The exception handler clears the headers set before it, and writes its own caching headers.
    [Theory]
    [InlineData(StatusCodes.Status400BadRequest)]
    [InlineData(StatusCodes.Status500InternalServerError)]
    public async Task An_API_error_from_an_exception_is_not_stored(int status)
    {
        await using var api = new StudioApi { WebRoot = _spa.Path }
            .WithServices(services => services.AddScoped<ICurrentUser>(_ => new ThrowingUser(() =>
                status == StatusCodes.Status500InternalServerError
                    ? new InvalidOperationException()
                    : new BadHttpRequestException("unreadable", status))));
        using var client = api.CreateClientWithoutToken("ann", StudioRoles.Viewer);

        using var response = await client.GetPathAsync("/api/v1/me");

        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal("no-store", Assert.Single(response.Headers.GetValues("Cache-Control")));
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/assets/app.js")]
    public async Task The_files_of_the_SPA_stay_cacheable(string path)
    {
        await using var api = new StudioApi { WebRoot = _spa.Path };
        using var client = api.CreateClient();

        using var response = await client.GetPathAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(response.Headers.CacheControl?.NoStore ?? false);
    }

    public void Dispose() => _spa.Dispose();
}
