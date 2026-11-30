using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Identity.Web;
using Microsoft.Net.Http.Headers;
using RulesEngine.Api.Http;

namespace RulesEngine.Api.Auth;

/// <summary>
/// The check on the operations only Rule Studio may call. It is made by the endpoint, not declared on it: whether an
/// evaluation needs it depends on the body. Only here is a caller authenticated, so that nothing about signing in,
/// such as an unreachable tenant, can affect the anonymous operations.
/// </summary>
internal static partial class StudioAccess
{
    /// <summary>The app role a caller needs.</summary>
    private const string Role = "RulesEngine.Studio";

    private const string LogCategory = "RulesEngine.Api.Authentication";

    /// <summary>Returns null when the caller has the role, and otherwise the 401 or 403 to answer with.</summary>
    public static async Task<IResult?> CheckAsync(HttpContext http)
    {
        var caller = await AuthenticateAsync(http).ConfigureAwait(false);
        if (caller?.Identity?.IsAuthenticated != true)
        {
            http.Response.Headers[HeaderNames.WWWAuthenticate] = "Bearer";
            return ApiProblems.Unauthorized();
        }

        return caller.IsInRole(Role) && !IsDelegated(caller) ? null : ApiProblems.Forbidden();
    }

    /// <summary>Returns null when the request names no caller, or the caller cannot be checked.</summary>
    private static async Task<ClaimsPrincipal?> AuthenticateAsync(HttpContext http)
    {
        var schemes = http.RequestServices.GetRequiredService<IAuthenticationSchemeProvider>();
        if (await schemes.GetDefaultAuthenticateSchemeAsync().ConfigureAwait(false) is null)
        {
            return null;
        }

        try
        {
            return (await http.AuthenticateAsync().ConfigureAwait(false)).Principal;
        }
        catch (Exception exception) when (!http.RequestAborted.IsCancellationRequested)
        {
            // A caller who cannot be checked is not let in. The message could quote the token.
            LogFailure(
                http.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(LogCategory),
                SafeExceptionText.Describe(exception));
            return null;
        }
    }

    // A scope marks a token issued for a signed-in user. Only applications, with their own app roles, may call. The
    // claim has the long name when the bearer handler maps inbound claim types.
    private static bool IsDelegated(ClaimsPrincipal caller) =>
        caller.HasClaim(claim => claim.Type is ClaimConstants.Scp or ClaimConstants.Scope);

    [LoggerMessage(Level = LogLevel.Error, Message = "A caller could not be authenticated: {Error}")]
    private static partial void LogFailure(ILogger logger, string error);
}
