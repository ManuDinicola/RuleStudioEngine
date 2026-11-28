using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;

namespace RuleStudio.Api.Auth;

/// <summary>
/// API calls that are not allowed get 401 or 403 problem details, never the scheme's own answer (with Entra a
/// redirect to the sign-in page). Other paths, such as <c>/auth/login</c>, keep the scheme's answer.
/// </summary>
internal sealed class ApiAuthorizationResultHandler : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler _schemes = new();

    public Task HandleAsync(
        RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult authorizeResult)
    {
        if (authorizeResult.Succeeded || !StudioPaths.IsApi(context.Request))
        {
            return _schemes.HandleAsync(next, context, policy, authorizeResult);
        }

        var signedIn = context.User.Identity?.IsAuthenticated == true;
        var problem = authorizeResult.Forbidden && signedIn ? StudioProblems.Forbidden() : StudioProblems.Unauthorized();
        return problem.ExecuteAsync(context);
    }
}
