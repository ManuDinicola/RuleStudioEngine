using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using RuleStudio.Api.Auth;

namespace RuleStudio.Api.Tests.Auth;

public sealed class RoleTests
{
    [Fact]
    public async Task An_anonymous_caller_gets_401_without_a_redirect()
    {
        await using var api = new StudioApi();
        using var client = api.CreateAnonymousClient();

        using var response = await client.GetPathAsync("/api/v1/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Null(response.Headers.Location);
        Assert.Equal("unauthorized", await response.ReadProblemTypeAsync());
    }

    [Theory]
    [InlineData]
    [InlineData("RuleStudio.Admin")]
    [InlineData("RulesEngine.Studio")]
    [InlineData("rulestudio.viewer")]
    public async Task A_user_without_a_Studio_role_gets_403(params string[] roles)
    {
        await using var api = new StudioApi();
        using var client = api.CreateClientWithoutToken("ann", roles);

        using var response = await client.GetPathAsync("/api/v1/me");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Null(response.Headers.Location);
        Assert.Equal("forbidden", await response.ReadProblemTypeAsync());
    }

    [Theory]
    [InlineData(StudioRoles.Viewer, new[] { StudioRoles.Viewer }, false, false)]
    [InlineData(StudioRoles.Editor, new[] { StudioRoles.Viewer, StudioRoles.Editor }, true, false)]
    [InlineData(
        StudioRoles.Publisher, new[] { StudioRoles.Viewer, StudioRoles.Editor, StudioRoles.Publisher }, true, true)]
    public async Task Me_names_the_user_and_the_roles_each_role_includes(
        string role, string[] roles, bool canEdit, bool canPublish)
    {
        await using var api = new StudioApi();
        using var client = api.CreateClientWithoutToken("ann@example.test", role);

        using var response = await client.GetPathAsync("/api/v1/me");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var me = await response.ReadJsonAsync();
        Assert.Equal("ann@example.test", me.GetProperty("name").GetString());
        Assert.Equal(roles, me.GetProperty("roles").EnumerateArray().Select(item => item.GetString()));
        Assert.Equal(canEdit, me.GetProperty("canEdit").GetBoolean());
        Assert.Equal(canPublish, me.GetProperty("canPublish").GetBoolean());
        Assert.False(string.IsNullOrEmpty(me.GetProperty("antiforgeryToken").GetString()));
    }

    [Fact]
    public async Task Me_lists_only_Studio_roles_once_each()
    {
        await using var api = new StudioApi();
        using var client = api.CreateClientWithoutToken(
            "ann", StudioRoles.Publisher, "Other.Role", StudioRoles.Viewer);

        var me = await (await client.GetPathAsync("/api/v1/me")).ReadJsonAsync();

        Assert.Equal(
            [StudioRoles.Viewer, StudioRoles.Editor, StudioRoles.Publisher],
            me.GetProperty("roles").EnumerateArray().Select(item => item.GetString()));
    }

    [Theory]
    [InlineData("Development", false)]
    [InlineData("Production", true)]
    [InlineData("Staging", false)]
    public async Task Four_eyes_is_on_except_in_Development(string environment, bool fourEyes)
    {
        await using var api = new StudioApi { EnvironmentName = environment }.WithSettings(StudioApi.Entra);
        using var scope = api.Services.CreateScope();

        // Production has no DevAuth, so this reads the setting /me reports through the same options.
        var options = scope.ServiceProvider
            .GetRequiredService<IOptions<StudioOptions>>().Value;

        Assert.Equal(fourEyes, options.RequireFourEyes);
    }

    [Fact]
    public async Task Me_reports_four_eyes_as_set()
    {
        await using var api = new StudioApi().WithSetting("RuleStudio:RequireFourEyes", "true");
        using var client = api.CreateClientWithoutToken("ann", StudioRoles.Viewer);

        var me = await (await client.GetPathAsync("/api/v1/me")).ReadJsonAsync();

        Assert.True(me.GetProperty("fourEyes").GetBoolean());
    }

    // Each policy, for every role, as Microsoft Entra ID's "roles" claim and as DevAuth's role claim.
    [Theory]
    [InlineData(StudioPolicies.Viewer, StudioRoles.Viewer, true)]
    [InlineData(StudioPolicies.Viewer, StudioRoles.Editor, true)]
    [InlineData(StudioPolicies.Viewer, StudioRoles.Publisher, true)]
    [InlineData(StudioPolicies.Editor, StudioRoles.Viewer, false)]
    [InlineData(StudioPolicies.Editor, StudioRoles.Editor, true)]
    [InlineData(StudioPolicies.Editor, StudioRoles.Publisher, true)]
    [InlineData(StudioPolicies.Publisher, StudioRoles.Viewer, false)]
    [InlineData(StudioPolicies.Publisher, StudioRoles.Editor, false)]
    [InlineData(StudioPolicies.Publisher, StudioRoles.Publisher, true)]
    [InlineData(StudioPolicies.Viewer, "Other.Role", false)]
    public async Task Each_role_includes_the_rights_of_the_roles_before_it(string policy, string role, bool allowed)
    {
        await using var api = new StudioApi();
        var authorization = api.Services.GetRequiredService<IAuthorizationService>();

        foreach (var roleClaimType in new[] { "roles", ClaimTypes.Role })
        {
            var user = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim("name", "ann"), new Claim(roleClaimType, role)], "Test", "name", roleClaimType));

            var result = await authorization.AuthorizeAsync(user, policy);

            Assert.Equal(allowed, result.Succeeded);
        }
    }

    [Fact]
    public async Task Every_endpoint_without_its_own_policy_requires_Viewer()
    {
        await using var api = new StudioApi();
        var options = api.Services
            .GetRequiredService<IOptions<AuthorizationOptions>>().Value;

        Assert.Same(options.GetPolicy(StudioPolicies.Viewer), options.FallbackPolicy);
    }

    [Fact]
    public async Task An_unknown_API_path_is_401_before_404()
    {
        await using var api = new StudioApi();
        using var anonymous = api.CreateAnonymousClient();
        using var viewer = api.CreateClientWithoutToken("ann", StudioRoles.Viewer);

        using var hidden = await anonymous.GetPathAsync("/api/v1/nothing-here");
        using var missing = await viewer.GetPathAsync("/api/v1/nothing-here");

        Assert.Equal(HttpStatusCode.Unauthorized, hidden.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal("not-found", await missing.ReadProblemTypeAsync());
    }
}
