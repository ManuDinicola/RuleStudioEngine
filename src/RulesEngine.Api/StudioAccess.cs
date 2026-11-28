using Microsoft.Net.Http.Headers;

namespace RulesEngine.Api;

/// <summary>
/// The check on the operations only Rule Studio may call. It is made by the endpoint, not declared on it: whether an
/// evaluation needs it depends on the body.
/// </summary>
internal static class StudioAccess
{
    /// <summary>The app role a caller needs.</summary>
    private const string Role = "RulesEngine.Studio";

    /// <summary>Returns null when the caller has the role, and otherwise the 401 or 403 to answer with.</summary>
    public static IResult? Check(HttpContext http)
    {
        if (http.User.Identity?.IsAuthenticated != true)
        {
            http.Response.Headers[HeaderNames.WWWAuthenticate] = "Bearer";
            return ApiProblems.Unauthorized();
        }

        return http.User.IsInRole(Role) ? null : ApiProblems.Forbidden();
    }
}
