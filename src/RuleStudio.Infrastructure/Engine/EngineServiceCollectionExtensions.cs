using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Identity.Abstractions;
using Microsoft.Identity.Web;
using Microsoft.Identity.Web.TokenCacheProviders.InMemory;
using RuleStudio.Application.Engine;

namespace RuleStudio.Infrastructure.Engine;

/// <summary>Registers the engine client.</summary>
public static class EngineServiceCollectionExtensions
{
    private const int MaxTimeoutSeconds = 600;

    /// <summary>
    /// Adds <see cref="IEngineClient"/> and <see cref="ICodeRuleUsage"/> from the <c>RuleStudio:Engine</c> settings.
    /// Settings that cannot work throw here, so that the host does not start.
    /// </summary>
    /// <param name="services">The services.</param>
    /// <param name="configuration">Holds <c>RuleStudio:Engine</c> and <c>AzureAd</c>.</param>
    /// <param name="environment">The development header is allowed in Development only.</param>
    /// <param name="entraScheme">The authentication scheme configured from <c>AzureAd</c>.</param>
    public static IServiceCollection AddEngineClient(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment,
        string entraScheme)
    {
        var options = configuration.GetSection(EngineOptions.SectionName).Get<EngineOptions>() ?? new EngineOptions();
        var baseAddress = BaseAddress(options, environment);
        if (options.TimeoutSeconds is < 1 or > MaxTimeoutSeconds)
        {
            throw Invalid(nameof(EngineOptions.TimeoutSeconds), $"must be 1 to {MaxTimeoutSeconds}");
        }

        var client = services.AddHttpClient(
                EngineHttp.ClientName,
                http =>
                {
                    http.BaseAddress = baseAddress;
                    http.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
                })
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                UseCookies = false,
                PooledConnectionLifetime = TimeSpan.FromMinutes(2),
            });

        if (options.DevAuth)
        {
            if (!environment.IsDevelopment())
            {
                throw Invalid(nameof(EngineOptions.DevAuth), "is only allowed in Development");
            }

            services.AddTransient<EngineDevelopmentHeaderHandler>();
            client.AddHttpMessageHandler<EngineDevelopmentHeaderHandler>();
        }
        else
        {
            AddAppToken(services, client, configuration, options.Scope, entraScheme);
        }

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IEngineClient, EngineClient>();
        services.AddSingleton<ICodeRuleUsage, NoCodeRuleUsage>();
        return services;
    }

    private static void AddAppToken(
        IServiceCollection services,
        IHttpClientBuilder client,
        IConfiguration configuration,
        string? scope,
        string entraScheme)
    {
        if (string.IsNullOrWhiteSpace(scope))
        {
            throw Invalid(nameof(EngineOptions.Scope), "is required to ask for the engine's token");
        }

        if (string.IsNullOrWhiteSpace(configuration["AzureAd:ClientId"]))
        {
            throw new InvalidOperationException(
                "AzureAd:ClientId is not set, so Studio cannot ask for a token for the engine. Set the AzureAd "
                + "settings, with AzureAd:ClientCredentials.");
        }

        // Token acquisition only: the sign-in stays as it is.
        services.AddTokenAcquisition(isTokenAcquisitionSingleton: true);
        services.AddInMemoryTokenCaches();
        client.AddHttpMessageHandler(provider => new EngineTokenHandler(
            provider.GetRequiredService<IAuthorizationHeaderProvider>(), scope, entraScheme));
    }

    // Ends with a slash, so that a path in the address is kept in front of the engine's own paths.
    private static Uri BaseAddress(EngineOptions options, IHostEnvironment environment)
    {
        if (!Uri.TryCreate(options.BaseUrl?.TrimEnd('/') + "/", UriKind.Absolute, out var address)
            || (address.Scheme != Uri.UriSchemeHttp && address.Scheme != Uri.UriSchemeHttps))
        {
            throw Invalid(nameof(EngineOptions.BaseUrl), "must be the engine's http or https address");
        }

        return environment.IsDevelopment() || address.Scheme == Uri.UriSchemeHttps
            ? address
            : throw Invalid(nameof(EngineOptions.BaseUrl), "must use https outside Development");
    }

    private static InvalidOperationException Invalid(string setting, string problem) =>
        new($"{EngineOptions.SectionName}:{setting} {problem}.");
}
