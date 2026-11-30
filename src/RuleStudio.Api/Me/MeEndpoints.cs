using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;
using RuleStudio.Api.Auth;
using RuleStudio.Application;
using RuleStudio.Application.Ports;

namespace RuleStudio.Api.Me;

internal static class MeEndpoints
{
    public static RouteGroupBuilder MapMe(this RouteGroupBuilder api)
    {
        api.MapGet("/me", GetMe)
            .WithName("GetMe")
            .WithSummary("The signed-in user, their roles and the antiforgery token.")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
        return api;
    }

    private static Ok<MeResponse> GetMe(
        HttpContext context, ICurrentUser user, IAntiforgery antiforgery, IOptions<StudioOptions> options)
    {
        // Each role includes the ones before it, so the user has every role up to their highest.
        var highest = StudioRoles.All.LastOrDefault(context.User.IsInRole);
        string[] roles = highest is null ? [] : [.. StudioRoles.All.TakeWhile(role => role != highest), highest];
        return TypedResults.Ok(new MeResponse(
            user.Name,
            roles,
            roles.Contains(StudioRoles.Editor),
            roles.Contains(StudioRoles.Publisher),
            options.Value.RequireFourEyes,
            antiforgery.GetAndStoreTokens(context).RequestToken!));
    }
}
