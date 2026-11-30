using Microsoft.Extensions.DependencyInjection;
using RuleStudio.Application.Engine;
using RuleStudio.Application.Ports;
using RuleStudio.Infrastructure.Engine;

namespace RuleStudio.Api.Tests.Engine;

internal static class StubEngineExtensions
{
    public static StudioApi WithEngine(this StudioApi api, HttpMessageHandler handler) =>
        api.WithServices(services => services.AddHttpClient(EngineHttp.ClientName)
            .ConfigurePrimaryHttpMessageHandler(() => handler));

    public static IEngineClient EngineClient(this StudioApi api) =>
        api.Services.GetRequiredService<IEngineClient>();
}
