using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;

namespace RuleStudio.Api.Auth;

/// <summary>
/// <c>GET /auth/login?returnUrl=/path</c> signs in (with Entra: through its sign-in page) and returns to that local
/// path; <c>GET /auth/logout</c> signs out and returns to <c>/</c>. Both are pages the browser navigates to, not API
/// calls. Logout is a GET, so another site can send the browser to it. <c>SameSite=Strict</c> does not help: signing
/// out needs no cookie in the request, as the answer deletes the cookie and (with Entra) goes to its sign-out page.
/// So it signs out only when <c>Sec-Fetch-Site</c> says Studio or the user asked (<c>same-origin</c>, <c>none</c>) or
/// is absent (a browser that does not send it); otherwise it only redirects to <c>/</c>.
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
            return !AskedHere(context.Request)
                || await schemes.GetSchemeAsync(OpenIdConnectDefaults.AuthenticationScheme) is null
                ? Results.Redirect(properties.RedirectUri)
                : Results.SignOut(
                    properties,
                    [CookieAuthenticationDefaults.AuthenticationScheme, OpenIdConnectDefaults.AuthenticationScheme]);
        });

        return app;
    }

    private static bool AskedHere(HttpRequest request)
    {
        var site = request.Headers["Sec-Fetch-Site"];
        return site.Count == 0 || site == "same-origin" || site == "none";
    }

    // A path on this site: "/x", but not "//host" or "/\host", which browsers read as another site. Only visible ASCII:
    // anything else cannot go into the Location header, and a path has it percent-encoded.
    private static bool IsLocal(string? url) =>
        !string.IsNullOrEmpty(url)
        && url[0] == '/'
        && (url.Length == 1 || (url[1] != '/' && url[1] != '\\'))
        && url.All(character => character is >= '!' and <= '~');
}
