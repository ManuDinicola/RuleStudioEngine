extern alias engine;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using RuleStudio.Application.Engine;
using RuleStudio.Application.Ports;
using RuleStudio.Infrastructure.Engine;
using RulesEngine.Application.Ports.Driven;

namespace RuleStudio.Api.Tests.Engine;

/// <summary>
/// The real engine in a test server (Development, so it accepts DevAuth) and a Studio whose engine client sends its
/// requests to it.
/// </summary>
internal sealed class EngineInMemory : IAsyncDisposable
{
    private readonly WebApplicationFactory<engine::Program> _engine;

    public EngineInMemory(
        string? failingRule = null, TimeProvider? time = null, Action<IWebHostBuilder>? configureEngine = null)
    {
        WebApplicationFactory<engine::Program> factory = new();
        if (configureEngine is not null)
        {
            factory = factory.WithWebHostBuilder(configureEngine);
        }

        _engine = failingRule is null
            ? factory
            : factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(
                services => Break(services, failingRule)));

        Studio = new StudioApi().WithServices(services =>
        {
            services.AddHttpClient(EngineHttp.ClientName)
                .ConfigurePrimaryHttpMessageHandler(() => new CountingHandler(Requests, _engine.Server.CreateHandler()));
            // No database here; a test of the usage counts says what they are.
            services.AddSingleton<ICodeRuleUsage>(new FixedUsage([]));
            if (time is not null)
            {
                services.AddSingleton(time);
            }
        });
    }

    public StudioApi Studio { get; }

    /// <summary>The path of every request Studio sent to the engine.</summary>
    public List<string> Requests { get; } = [];

    public IEngineClient Client => Studio.Services.GetRequiredService<IEngineClient>();

    /// <summary>A client of the engine itself, as an application that asks for decisions.</summary>
    public HttpClient CreateEngineClient() => _engine.CreateClient();

    public async ValueTask DisposeAsync()
    {
        await Studio.DisposeAsync();
        await _engine.DisposeAsync();
    }

    // Makes one registered rule throw, as a broken rule would.
    private static void Break(IServiceCollection services, string ruleId)
    {
        var real = services.Single(service => service.ServiceType == typeof(IRuleRegistry));
        services.Remove(real);
        services.AddSingleton<IRuleRegistry>(provider =>
            new BrokenRuleRegistry((IRuleRegistry)real.ImplementationFactory!(provider), ruleId));
    }
}
