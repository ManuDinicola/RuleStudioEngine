using RuleStudio.Api.RuleSets;
using RuleStudio.Application.Audit;

namespace RuleStudio.Api.Audit;

/// <summary>The audit log.</summary>
internal static class AuditEndpoints
{
    public static RouteGroupBuilder MapAudit(this RouteGroupBuilder api)
    {
        api.MapGet("/audit", Query)
            .WithName("ListAuditEvents")
            .WithSummary("The audit events that match, newest first, a page at a time.")
            .Produces<AuditPage>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
        return api;
    }

    private static async Task<IResult> Query(
        AuditService service,
        CancellationToken ct,
        string? entityType = null,
        string? entityId = null,
        string? actor = null,
        DateTimeOffset? from = null,
        DateTimeOffset? to = null,
        int page = 1,
        int pageSize = AuditService.DefaultPageSize)
    {
        var query = new AuditQuery(entityType, entityId, actor, from, to, page, pageSize);
        return RuleSetEndpoints.Answer(await service.QueryAsync(query, ct).ConfigureAwait(false), TypedResults.Ok);
    }
}
