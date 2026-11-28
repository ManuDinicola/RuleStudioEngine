using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace RuleStudio.Api.Tests.Auth;

/// <summary><c>/auth/login</c> and <c>/auth/logout</c> with DevAuth, where the user is signed in already.</summary>
public sealed class LoginTests
{
    [Theory]
    [InlineData("/auth/login?returnUrl=/rule-sets/loan", "/rule-sets/loan")]
    [InlineData("/auth/login?returnUrl=%2Frule-sets%3Fq%3D1", "/rule-sets?q=1")]
    [InlineData("/auth/login", "/")]
    [InlineData("/auth/login?returnUrl=https://evil.test/", "/")]
    [InlineData("/auth/login?returnUrl=//evil.test/", "/")]
    [InlineData("/auth/login?returnUrl=/%5Cevil.test/", "/")]
    [InlineData("/auth/login?returnUrl=rule-sets", "/")]
    [InlineData("/auth/login?returnUrl=/%C3%A9", "/")]
    [InlineData("/auth/login?returnUrl=/a%20b", "/")]
    [InlineData("/auth/login?returnUrl=/a%7Fb", "/")]
    [InlineData("/auth/login?returnUrl=/a%0D%0Ab", "/")]
    [InlineData("/auth/login?returnUrl=/%21~", "/!~")]
    public async Task Login_returns_to_a_local_page_only(string path, string location)
    {
        await using var api = new StudioApi();
        using var client = Client(api);

        using var response = await client.GetPathAsync(path);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(location, response.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task Login_without_a_user_challenges()
    {
        await using var api = new StudioApi();
        using var client = Client(api);
        client.DefaultRequestHeaders.TryAddWithoutValidation("X-Dev-User", " ");

        using var response = await client.GetPathAsync("/auth/login");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Logout_returns_to_the_start_page()
    {
        await using var api = new StudioApi();
        using var client = Client(api);

        using var response = await client.GetPathAsync("/auth/logout");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/", response.Headers.Location!.OriginalString);
    }

    private static HttpClient Client(StudioApi api) =>
        api.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
}
