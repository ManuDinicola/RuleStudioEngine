using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace RuleStudio.Api.Auth;

/// <summary>
/// Local development only: every request is made by the user of <see cref="DevAuthOptions"/>. A test or end-to-end
/// run can name another one per request: the header <c>X-Dev-User</c> with <c>X-Dev-Roles</c> (comma-separated; no
/// roles when absent), or else the cookie <c>dev-user</c> (<c>name|role,role</c>, URL-encoded or not). A blank name is
/// nobody. It proves nothing, so only <see cref="StudioAuthentication"/> registers it, and only in Development.
/// </summary>
internal sealed class DevAuthHandler(IOptionsMonitor<DevAuthOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<DevAuthOptions>(options, logger, encoder)
{
    public const string SchemeName = "DevAuth";

    public const string UserHeader = "X-Dev-User";
    public const string RolesHeader = "X-Dev-Roles";
    public const string Cookie = "dev-user";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var (user, roles) = Caller();
        if (string.IsNullOrWhiteSpace(user))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var identity = new ClaimsIdentity(
            [new Claim(ClaimTypes.Name, user.Trim()), .. roles.Select(role => new Claim(ClaimTypes.Role, role))],
            SchemeName);
        return Task.FromResult(
            AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName)));
    }

    private (string User, IEnumerable<string> Roles) Caller()
    {
        var headers = Request.Headers;
        if (headers.TryGetValue(UserHeader, out var user))
        {
            return (user.ToString(), headers.TryGetValue(RolesHeader, out var roles) ? Split(roles.ToString()) : []);
        }

        var cookie = CookieValue();
        if (cookie is not null)
        {
            var parts = Uri.UnescapeDataString(cookie).Split('|', 2);
            return (parts[0], parts.Length > 1 ? Split(parts[1]) : []);
        }

        return (Options.User, Options.Roles);
    }

    // Read from the header itself: ASP.NET's cookie parser stops a value at a comma, which "role,role" has.
    private string? CookieValue()
    {
        const string Name = Cookie + "=";
        foreach (var header in Request.Headers.Cookie)
        {
            foreach (var pair in (header ?? "").Split(';', StringSplitOptions.TrimEntries))
            {
                if (pair.StartsWith(Name, StringComparison.Ordinal))
                {
                    return pair[Name.Length..].Trim('"');
                }
            }
        }

        return null;
    }

    private static string[] Split(string roles) =>
        roles.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
