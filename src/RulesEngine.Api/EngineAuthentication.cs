using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Identity.Web;

namespace RulesEngine.Api;

/// <summary>
/// Who can call the service: Microsoft Entra ID bearer tokens when <c>AzureAd:ClientId</c> is set, and the
/// development header when the environment is Development and <c>RulesEngine:Authentication:DevAuth</c> is true. With
/// neither, no scheme is registered, so every caller is anonymous and the protected operations answer 401.
/// </summary>
internal static class EngineAuthentication
{
    private const string EntraSection = "AzureAd";

    // Picks one of the two schemes by the request's header, when both are registered.
    private const string EitherScheme = "BearerOrDevAuth";

    public static IServiceCollection AddEngineAuthentication(
        this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        var entra = !string.IsNullOrWhiteSpace(configuration[$"{EntraSection}:ClientId"]);
        var development = environment.IsDevelopment()
            && configuration.GetValue<bool>("RulesEngine:Authentication:DevAuth");

        var authentication = entra && development
            ? services.AddAuthentication(EitherScheme)
            : services.AddAuthentication();

        if (entra)
        {
            authentication.AddMicrosoftIdentityWebApi(configuration, EntraSection);

            // Built at startup: incomplete settings would otherwise fail every request, anonymous ones included.
            services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme).ValidateOnStart();
        }

        if (development)
        {
            authentication.AddScheme<AuthenticationSchemeOptions, DevAuthHandler>(DevAuthHandler.SchemeName, null);
        }

        if (entra && development)
        {
            authentication.AddPolicyScheme(
                EitherScheme,
                null,
                options => options.ForwardDefaultSelector = context => DevAuthHandler.IsMeantFor(context.Request)
                    ? DevAuthHandler.SchemeName
                    : JwtBearerDefaults.AuthenticationScheme);
        }

        return services;
    }
}
