using System.Net;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.DependencyInjection;
using RuleStudio.Api.Auth;

namespace RuleStudio.Api.Tests.Auth;

public sealed class DevAuthTests
{
    [Fact]
    public async Task Without_overrides_the_user_and_roles_come_from_the_settings()
    {
        await using var api = new StudioApi()
            .WithSetting("RuleStudio:DevAuth:User", "settings.user")
            .WithSetting("RuleStudio:DevAuth:Roles:0", StudioRoles.Editor);
        using var client = api.CreateClient();

        var me = await (await client.GetPathAsync("/api/v1/me")).ReadJsonAsync();

        Assert.Equal("settings.user", me.GetProperty("name").GetString());
        Assert.True(me.GetProperty("canEdit").GetBoolean());
        Assert.False(me.GetProperty("canPublish").GetBoolean());
    }

    [Fact]
    public async Task The_development_settings_sign_in_a_publisher()
    {
        await using var api = new StudioApi();
        using var client = api.CreateClient();

        using var response = await client.GetPathAsync("/api/v1/me");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True((await response.ReadJsonAsync()).GetProperty("canPublish").GetBoolean());
    }

    [Fact]
    public async Task The_headers_override_the_settings()
    {
        await using var api = new StudioApi();
        using var client = api.CreateClientWithoutToken("header.user", StudioRoles.Viewer);

        var me = await (await client.GetPathAsync("/api/v1/me")).ReadJsonAsync();

        Assert.Equal("header.user", me.GetProperty("name").GetString());
        Assert.False(me.GetProperty("canEdit").GetBoolean());
    }

    [Fact]
    public async Task A_user_header_without_roles_is_a_user_without_roles()
    {
        await using var api = new StudioApi();
        using var client = api.CreateClient();
        client.DefaultRequestHeaders.TryAddWithoutValidation("X-Dev-User", "header.user");

        using var response = await client.GetPathAsync("/api/v1/me");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task A_roles_header_without_a_user_is_ignored()
    {
        await using var api = new StudioApi();
        using var client = api.CreateClient();
        client.DefaultRequestHeaders.TryAddWithoutValidation("X-Dev-Roles", StudioRoles.Viewer);

        var me = await (await client.GetPathAsync("/api/v1/me")).ReadJsonAsync();

        Assert.Equal("developer", me.GetProperty("name").GetString());
        Assert.True(me.GetProperty("canPublish").GetBoolean());
    }

    [Theory]
    [InlineData("cookie.user|RuleStudio.Editor,RuleStudio.Viewer")]
    [InlineData("cookie.user%7CRuleStudio.Editor%2CRuleStudio.Viewer")]
    [InlineData("\"cookie.user|RuleStudio.Editor,RuleStudio.Viewer\"")]
    public async Task The_cookie_overrides_the_settings(string value)
    {
        await using var api = new StudioApi();
        using var client = api.CreateClient();
        client.DefaultRequestHeaders.TryAddWithoutValidation("Cookie", $"other=1; dev-user={value}; more=2");

        var me = await (await client.GetPathAsync("/api/v1/me")).ReadJsonAsync();

        Assert.Equal("cookie.user", me.GetProperty("name").GetString());
        Assert.True(me.GetProperty("canEdit").GetBoolean());
        Assert.False(me.GetProperty("canPublish").GetBoolean());
    }

    [Fact]
    public async Task The_headers_win_over_the_cookie()
    {
        await using var api = new StudioApi();
        using var client = api.CreateClientWithoutToken("header.user", StudioRoles.Viewer);
        client.DefaultRequestHeaders.TryAddWithoutValidation("Cookie", "dev-user=cookie.user|RuleStudio.Publisher");

        var me = await (await client.GetPathAsync("/api/v1/me")).ReadJsonAsync();

        Assert.Equal("header.user", me.GetProperty("name").GetString());
        Assert.False(me.GetProperty("canEdit").GetBoolean());
    }

    [Theory]
    [InlineData("X-Dev-User", "   ")]
    [InlineData("Cookie", "dev-user=|RuleStudio.Publisher")]
    public async Task An_empty_user_is_nobody(string header, string value)
    {
        await using var api = new StudioApi();
        using var client = api.CreateClient();
        client.DefaultRequestHeaders.TryAddWithoutValidation(header, value);

        using var response = await client.GetPathAsync("/api/v1/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Without_a_user_in_the_settings_nobody_is_signed_in()
    {
        await using var api = new StudioApi().WithSetting("RuleStudio:DevAuth:User", "");
        using var client = api.CreateClient();

        using var response = await client.GetPathAsync("/api/v1/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // SPEC 2 section 13: DevAuth is registered only in Development.
    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public async Task Outside_Development_the_DevAuth_scheme_is_not_registered(string environment)
    {
        await using var api = new StudioApi { EnvironmentName = environment }.WithSettings(StudioApi.Entra);

        var schemes = await api.Services.GetRequiredService<IAuthenticationSchemeProvider>().GetAllSchemesAsync();

        Assert.NotEmpty(schemes);
        Assert.DoesNotContain(schemes, scheme => scheme.Name == DevAuthHandler.SchemeName);
        Assert.DoesNotContain(schemes, scheme => scheme.HandlerType == typeof(DevAuthHandler));
    }

    [Fact]
    public async Task Outside_Development_the_DevAuth_headers_and_cookie_sign_nobody_in()
    {
        await using var api = new StudioApi { EnvironmentName = "Production" }.WithSettings(StudioApi.Entra);
        using var client = api.CreateClientWithoutToken("ann", StudioRoles.Publisher);
        client.DefaultRequestHeaders.TryAddWithoutValidation("Cookie", "dev-user=ann|RuleStudio.Publisher");

        using var response = await client.GetPathAsync("/api/v1/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task In_Development_the_DevAuth_scheme_is_the_only_one()
    {
        await using var api = new StudioApi();

        var schemes = await api.Services.GetRequiredService<IAuthenticationSchemeProvider>().GetAllSchemesAsync();

        Assert.Equal([DevAuthHandler.SchemeName], schemes.Select(scheme => scheme.Name));
    }
}
