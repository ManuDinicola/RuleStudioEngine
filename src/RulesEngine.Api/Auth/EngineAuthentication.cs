using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Identity.Web;

namespace RulesEngine.Api.Auth;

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

            // Built at startup, so that incomplete settings stop it instead of failing sign-ins later.
            services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
                .Validate(
                    _ => NamesOneTenant(configuration[$"{EntraSection}:TenantId"]),
                    $"{EntraSection}:TenantId must be the tenant's GUID or a verified domain name. Shared values such "
                    + "as 'common', 'organizations' and 'consumers' would let other tenants in.")
                // An authority would be used instead of the one made from Instance and TenantId, past the check above.
                .Validate(
                    _ => string.IsNullOrWhiteSpace(configuration[$"{EntraSection}:Authority"]),
                    $"{EntraSection}:Authority must not be set: it could let other tenants in. Set "
                    + $"{EntraSection}:Instance and {EntraSection}:TenantId.")
                .ValidateOnStart();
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

    /// <summary>
    /// Stops ASP.NET from adding the authentication middleware, which it otherwise does by itself and which signs in
    /// every request. <see cref="StudioAccess"/> authenticates where it is needed.
    /// </summary>
    public static IApplicationBuilder LeaveAuthenticationToEndpoints(this IApplicationBuilder app)
    {
        // The marker UseAuthentication leaves; WebApplication has no public way to say this.
        app.Properties["__AuthenticationMiddlewareSet"] = true;
        return app;
    }

    // A domain has a dot, which none of the shared values has. Whether it is verified, only Entra knows.
    private static bool NamesOneTenant(string? tenant) =>
        Guid.TryParseExact(tenant, "D", out _)
        || (Uri.CheckHostName(tenant) == UriHostNameType.Dns && tenant!.Contains('.', StringComparison.Ordinal));
}
