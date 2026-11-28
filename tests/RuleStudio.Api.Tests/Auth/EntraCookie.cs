using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace RuleStudio.Api.Tests.Auth;

internal static class EntraCookie
{
    /// <summary>The sign-in cookie Studio itself would write for a user Entra signed in with these app roles.</summary>
    public static string For(StudioApi api, string user, params string[] roles)
    {
        var options = api.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(CookieAuthenticationDefaults.AuthenticationScheme);
        var identity = new ClaimsIdentity(
            [new Claim("preferred_username", user), .. roles.Select(role => new Claim("roles", role))],
            "AuthenticationTypes.Federation",
            "preferred_username",
            "roles");
        var ticket = new AuthenticationTicket(
            new ClaimsPrincipal(identity), CookieAuthenticationDefaults.AuthenticationScheme);
        return $"{options.Cookie.Name}={options.TicketDataFormat.Protect(ticket)}";
    }
}
