using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;

namespace RuleStudio.Api.Auth;

/// <summary>
/// <c>GET /auth/login?returnUrl=/path</c> signs in (with Entra: through its sign-in page) and returns to that local
/// path; <c>GET /auth/logout</c> signs out and returns to <c>/</c>. Both are pages the browser navigates to, not API
/// calls. Logout is a GET: the sign-in cookie is <c>SameSite=Strict</c>, so another site cannot sign anyone out.
/// </summary>
internal static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuth(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/auth").AllowAnonymous().ExcludeFromDescription();

        auth.MapGet("/login", (HttpContext context, string? returnUrl) =>
        {
            var target = IsLocal(returnUrl) ? returnUrl! : "/";
            return context.User.Identity?.IsAuthenticated == true
                ? Results.Redirect(target)
                : Results.Challenge(new AuthenticationProperties { RedirectUri = target });
        });

        auth.MapGet("/logout", async (HttpContext context, IAuthenticationSchemeProvider schemes) =>
        {
            var properties = new AuthenticationProperties { RedirectUri = "/" };
            return await schemes.GetSchemeAsync(OpenIdConnectDefaults.AuthenticationScheme) is null
                ? Results.Redirect(properties.RedirectUri)
                : Results.SignOut(
                    properties,
                    [CookieAuthenticationDefaults.AuthenticationScheme, OpenIdConnectDefaults.AuthenticationScheme]);
        });

        return app;
    }

    // A path on this site: "/x", but not "//host" or "/\host", which browsers read as another site.
    private static bool IsLocal(string? url) =>
        !string.IsNullOrEmpty(url)
        && url[0] == '/'
        && (url.Length == 1 || (url[1] != '/' && url[1] != '\\'))
        && !url.Any(char.IsControl);
}
