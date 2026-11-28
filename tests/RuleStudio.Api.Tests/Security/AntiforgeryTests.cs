using System.Net;
using RuleStudio.Api.Auth;

namespace RuleStudio.Api.Tests.Security;

public sealed class AntiforgeryTests
{
    public static TheoryData<string> UnsafeMethods => ["POST", "PUT", "PATCH", "DELETE"];

    [Theory]
    [MemberData(nameof(UnsafeMethods))]
    public async Task A_changing_API_call_without_the_token_is_400(string method)
    {
        await using var api = new StudioApi();
        using var client = api.CreateClientWithoutToken("ann", StudioRoles.Publisher);

        using var response = await client.SendPathAsync(new HttpMethod(method), "/api/v1/me");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("request-invalid", await response.ReadProblemTypeAsync());
    }

    [Theory]
    [MemberData(nameof(UnsafeMethods))]
    public async Task With_the_token_of_me_the_call_goes_through(string method)
    {
        await using var api = new StudioApi();
        using var client = await api.CreateClientAsync("ann", StudioRoles.Publisher);

        // No endpoint changes anything yet: passing the check reaches routing's 404.
        using var response = await client.SendPathAsync(new HttpMethod(method), "/api/v1/me");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task The_token_in_a_form_field_does_not_count()
    {
        await using var api = new StudioApi();
        using var client = await api.CreateClientAsync("ann", StudioRoles.Publisher);
        var token = Assert.Single(client.DefaultRequestHeaders.GetValues("X-XSRF-TOKEN"));
        client.DefaultRequestHeaders.Remove("X-XSRF-TOKEN");
        using var form = new FormUrlEncodedContent([new("__RequestVerificationToken", token)]);

        using var response = await client.PostAsync(
            new Uri("/api/v1/me", UriKind.Relative), form, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task The_token_without_its_cookie_is_400()
    {
        await using var api = new StudioApi();
        using var signedIn = await api.CreateClientAsync("ann", StudioRoles.Publisher);
        using var withoutCookie = api.CreateClientWithoutToken("ann", StudioRoles.Publisher);
        withoutCookie.DefaultRequestHeaders.TryAddWithoutValidation(
            "X-XSRF-TOKEN", signedIn.DefaultRequestHeaders.GetValues("X-XSRF-TOKEN"));

        using var response = await withoutCookie.SendPathAsync(HttpMethod.Post, "/api/v1/me");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task The_token_of_another_user_is_400()
    {
        await using var api = new StudioApi();
        using var client = await api.CreateClientAsync("ann", StudioRoles.Publisher);
        client.DefaultRequestHeaders.Remove("X-Dev-User");
        client.DefaultRequestHeaders.TryAddWithoutValidation("X-Dev-User", "bob");

        using var response = await client.SendPathAsync(HttpMethod.Post, "/api/v1/me");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_role_is_checked_before_the_token()
    {
        await using var api = new StudioApi();
        using var anonymous = api.CreateAnonymousClient();
        using var withoutRole = api.CreateClientWithoutToken("ann");

        using var unauthorized = await anonymous.SendPathAsync(HttpMethod.Post, "/api/v1/me");
        using var forbidden = await withoutRole.SendPathAsync(HttpMethod.Post, "/api/v1/me");

        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("HEAD")]
    [InlineData("OPTIONS")]
    public async Task Reading_needs_no_token(string method)
    {
        await using var api = new StudioApi();
        using var client = api.CreateClientWithoutToken("ann", StudioRoles.Viewer);

        using var response = await client.SendPathAsync(new HttpMethod(method), "/api/v1/nothing-here");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Outside_the_API_no_token_is_needed()
    {
        await using var api = new StudioApi();
        using var client = api.CreateClientWithoutToken("ann", StudioRoles.Viewer);

        using var response = await client.SendPathAsync(HttpMethod.Post, "/auth/nothing-here");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task The_antiforgery_cookie_is_http_only_and_strict()
    {
        await using var api = new StudioApi();
        using var client = api.CreateClientWithoutToken("ann", StudioRoles.Viewer);

        using var response = await client.GetPathAsync("/api/v1/me");

        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"));
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("no-store", response.Headers.CacheControl?.ToString(), StringComparison.Ordinal);
    }
}
