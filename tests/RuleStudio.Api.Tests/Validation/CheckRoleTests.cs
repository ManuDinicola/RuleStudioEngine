using System.Net;
using RuleStudio.Api.Auth;
using static RuleStudio.Api.Tests.RuleSets.RuleSetHost;

namespace RuleStudio.Api.Tests.Validation;

public sealed class CheckRoleTests
{
    private const string OneCase = "/test-cases/0193f0c2-7d4e-7a1b-9c21-5f6a8b90d3e4";

    [Theory]
    [InlineData("POST", "/draft/validate")]
    [InlineData("POST", "/draft/test-run")]
    [InlineData("GET", "/test-cases")]
    [InlineData("POST", "/test-cases")]
    [InlineData("PUT", OneCase)]
    [InlineData("DELETE", OneCase)]
    [InlineData("POST", "/test-cases/run")]
    public async Task Every_endpoint_needs_a_signed_in_user_with_a_role(string method, string path)
    {
        // No database: authorisation answers before anything is read.
        await using var api = new StudioApi();
        using var anonymous = api.CreateAnonymousClient();
        using var noRole = await api.CreateClientAsync("nora");

        using var unauthorized = await SendAsync(anonymous, new HttpMethod(method), Sets + "/loan" + path, "{}");
        using var forbidden = await SendAsync(noRole, new HttpMethod(method), Sets + "/loan" + path, "{}");

        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    [Theory]
    [InlineData("POST", "/test-cases")]
    [InlineData("PUT", OneCase)]
    [InlineData("DELETE", OneCase)]
    public async Task Changing_test_cases_needs_the_Editor_role(string method, string path)
    {
        await using var api = new StudioApi();
        using var viewer = await api.CreateClientAsync("vic", StudioRoles.Viewer);

        using var response = await SendAsync(viewer, new HttpMethod(method), Sets + "/loan" + path, "{}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("forbidden", await response.ReadProblemTypeAsync());
    }
}
