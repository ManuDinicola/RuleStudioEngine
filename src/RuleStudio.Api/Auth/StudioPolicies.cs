using Microsoft.AspNetCore.Authorization;

namespace RuleStudio.Api.Auth;

/// <summary>
/// The authorisation policies, one per role, each met by that role or a higher one. An endpoint names one with
/// <c>.RequireAuthorization(StudioPolicies.Editor)</c>; an endpoint that names none requires <see cref="Viewer"/>.
/// </summary>
internal static class StudioPolicies
{
    public const string Viewer = "Viewer";
    public const string Editor = "Editor";
    public const string Publisher = "Publisher";

    public static IServiceCollection AddStudioAuthorization(this IServiceCollection services)
    {
        services.AddSingleton<IAuthorizationMiddlewareResultHandler, ApiAuthorizationResultHandler>();
        services.AddAuthorizationBuilder()
            .AddPolicy(Viewer, AtLeast(StudioRoles.Viewer))
            .AddPolicy(Editor, AtLeast(StudioRoles.Editor))
            .AddPolicy(Publisher, AtLeast(StudioRoles.Publisher));

        // Secure by default: whatever endpoint (or path without one) does not say otherwise needs a Viewer.
        services.Configure<AuthorizationOptions>(options => options.FallbackPolicy = options.GetPolicy(Viewer));
        return services;
    }

    private static AuthorizationPolicy AtLeast(string role)
    {
        var roles = StudioRoles.All.SkipWhile(candidate => candidate != role).ToArray();
        return new AuthorizationPolicyBuilder().RequireAuthenticatedUser().RequireRole(roles).Build();
    }
}
