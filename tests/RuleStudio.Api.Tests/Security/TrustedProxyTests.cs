using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace RuleStudio.Api.Tests.Security;

/// <summary>
/// Behind a proxy that ends TLS, Studio takes the scheme from <c>X-Forwarded-Proto</c>, but only from a proxy it was
/// told to trust. HSTS, which only HTTPS requests get, shows which scheme Studio saw.
/// </summary>
public sealed class TrustedProxyTests : IDisposable
{
    private const string Proxy = "10.1.2.3";

    private readonly SpaFolder _spa = new();

    public void Dispose() => _spa.Dispose();

    [Theory]
    [InlineData(Proxy, Proxy)]
    [InlineData("10.1.0.0/16", Proxy)]
    [InlineData(Proxy, "::ffff:10.1.2.3")]
    public async Task A_trusted_proxy_says_the_request_came_over_HTTPS(string trusted, string caller)
    {
        await using var api = Api(caller).WithSetting("RuleStudio:TrustedProxies:0", trusted);

        Assert.True(await SeenAsHttpsAsync(api));
    }

    [Theory]
    [InlineData("10.1.2.4", Proxy)]
    [InlineData("10.2.0.0/16", Proxy)]
    [InlineData(Proxy, "127.0.0.1")]
    public async Task Another_caller_is_not_believed(string trusted, string caller)
    {
        await using var api = Api(caller).WithSetting("RuleStudio:TrustedProxies:0", trusted);

        Assert.False(await SeenAsHttpsAsync(api));
    }

    [Theory]
    [InlineData(Proxy)]
    [InlineData("127.0.0.1")]
    public async Task Without_trusted_proxies_nobody_is_believed(string caller)
    {
        await using var api = Api(caller);

        Assert.False(await SeenAsHttpsAsync(api));
    }

    [Theory]
    [InlineData("proxy.internal")]
    [InlineData("10.1.2.3/33")]
    [InlineData("0.0.0.0/0")]
    [InlineData("::/0")]
    [InlineData(" ")]
    public async Task A_setting_that_names_no_proxy_stops_startup(string trusted)
    {
        await using var api = Api(Proxy).WithSetting("RuleStudio:TrustedProxies:0", trusted);

        var error = Assert.Throws<InvalidOperationException>(() => api.CreateClient());

        Assert.Contains("RuleStudio:TrustedProxies", error.Message, StringComparison.Ordinal);
    }

    // The framework's switch trusts the forwarded headers of every caller.
    [Fact]
    public async Task The_framework_switch_that_trusts_every_caller_stops_startup()
    {
        await using var api = Api(Proxy).WithSetting("ForwardedHeaders_Enabled", "true");

        var error = Assert.Throws<InvalidOperationException>(() => api.CreateClient());

        Assert.Contains("RuleStudio:TrustedProxies", error.Message, StringComparison.Ordinal);
    }

    private StudioApi Api(string caller) => new StudioApi { EnvironmentName = "Production", WebRoot = _spa.Path }
        .WithSettings(StudioApi.Entra)
        .WithServices(services => services.AddSingleton<IStartupFilter>(new CallerAddress(IPAddress.Parse(caller))));

    private static async Task<bool> SeenAsHttpsAsync(StudioApi api)
    {
        using var client = api.CreateClient(
            new WebApplicationFactoryClientOptions { BaseAddress = new Uri("http://studio.test/") });
        client.DefaultRequestHeaders.Add("X-Forwarded-Proto", "https");

        using var response = await client.GetPathAsync("/");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return response.Headers.Contains("Strict-Transport-Security");
    }

    // The test server has no network, so it has no caller address of its own.
    private sealed class CallerAddress(IPAddress address) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, following) =>
            {
                context.Connection.RemoteIpAddress = address;
                return following(context);
            });
            next(app);
        };
    }
}
