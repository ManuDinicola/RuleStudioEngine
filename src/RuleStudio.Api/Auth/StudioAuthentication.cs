using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Identity.Web;

namespace RuleStudio.Api.Auth;

/// <summary>
/// Who uses Studio. With <c>AzureAd:ClientId</c> set: Microsoft Entra ID sign-in (OpenID Connect) kept in a cookie,
/// the backend-for-frontend way, so the browser never holds a token. Without it, in Development only: DevAuth.
/// Anywhere else without it the host does not start.
/// </summary>
internal static class StudioAuthentication
{
    private const string EntraSection = "AzureAd";

    public static IServiceCollection AddStudioAuthentication(
        this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        if (!string.IsNullOrWhiteSpace(configuration[$"{EntraSection}:ClientId"]))
        {
            AddEntra(services, configuration);
        }
        else if (environment.IsDevelopment())
        {
            services.AddAuthentication(DevAuthHandler.SchemeName)
                .AddScheme<DevAuthOptions, DevAuthHandler>(
                    DevAuthHandler.SchemeName, options => configuration.GetSection("RuleStudio:DevAuth").Bind(options));
        }
        else
        {
            throw new InvalidOperationException(
                $"{EntraSection}:ClientId is not set. Outside Development, Studio signs users in with Microsoft Entra "
                + $"ID: set {EntraSection}:Instance, {EntraSection}:TenantId and {EntraSection}:ClientId.");
        }

        return services;
    }

    private static void AddEntra(IServiceCollection services, IConfiguration configuration)
    {
        if (!NamesOneTenant(configuration[$"{EntraSection}:TenantId"]))
        {
            throw new InvalidOperationException(
                $"{EntraSection}:TenantId must be the tenant's GUID or a verified domain name. Shared values such as "
                + "'common', 'organizations' and 'consumers' would let other tenants in.");
        }

        // An authority would be used instead of the one made from Instance and TenantId, past the check above.
        if (!string.IsNullOrWhiteSpace(configuration[$"{EntraSection}:Authority"]))
        {
            throw new InvalidOperationException(
                $"{EntraSection}:Authority must not be set: it could let other tenants in. Set {EntraSection}:Instance "
                + $"and {EntraSection}:TenantId.");
        }

        // Requests are signed in by the cookie alone; only signing in goes to Entra, so an Entra outage stops
        // nothing else.
        services.AddAuthentication(options =>
            {
                options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = OpenIdConnectDefaults.AuthenticationScheme;
            })
            .AddMicrosoftIdentityWebApp(configuration, EntraSection);

        services.PostConfigure<CookieAuthenticationOptions>(
            CookieAuthenticationDefaults.AuthenticationScheme,
            options =>
            {
                options.Cookie.HttpOnly = true;
                options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
                options.Cookie.SameSite = SameSiteMode.Strict;

                // Roles come from the sign-in, so it ends after a working day however busy the user is.
                options.ExpireTimeSpan = TimeSpan.FromHours(8);
                options.SlidingExpiration = false;
            });
    }

    // A domain has a dot, which none of the shared values has. Whether it is verified, only Entra knows.
    private static bool NamesOneTenant(string? tenant) =>
        Guid.TryParseExact(tenant, "D", out _)
        || (Uri.CheckHostName(tenant) == UriHostNameType.Dns && tenant!.Contains('.', StringComparison.Ordinal));
}
