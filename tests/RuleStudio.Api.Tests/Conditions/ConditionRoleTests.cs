using System.Net;
using RuleStudio.Api.Auth;
using static RuleStudio.Api.Tests.RuleSets.RuleSetHost;

namespace RuleStudio.Api.Tests.Conditions;

public sealed class ConditionRoleTests
{
    [Theory]
    [InlineData("GET", "")]
    [InlineData("POST", "")]
    [InlineData("GET", "/a")]
    [InlineData("POST", "/a/versions")]
    [InlineData("GET", "/a/usages")]
    [InlineData("POST", "/a/evaluate")]
    [InlineData("POST", "/a/archive")]
    public async Task Every_endpoint_needs_a_signed_in_user_with_a_role(string method, string path)
    {
        // No database: authorisation answers before anything is read.
        await using var api = new StudioApi();
        using var anonymous = api.CreateAnonymousClient();
        using var noRole = await api.CreateClientAsync("nora");

        using var unauthorized = await SendAsync(
            anonymous, new HttpMethod(method), ConditionHost.Conditions + path, "{}");
        using var forbidden = await SendAsync(noRole, new HttpMethod(method), ConditionHost.Conditions + path, "{}");

        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("/a/versions")]
    [InlineData("/a/archive")]
    public async Task Changes_need_the_Editor_role(string path)
    {
        await using var api = new StudioApi();
        using var viewer = await api.CreateClientAsync("vic", StudioRoles.Viewer);

        using var response = await SendAsync(viewer, HttpMethod.Post, ConditionHost.Conditions + path, "{}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("forbidden", await response.ReadProblemTypeAsync());
    }
}
