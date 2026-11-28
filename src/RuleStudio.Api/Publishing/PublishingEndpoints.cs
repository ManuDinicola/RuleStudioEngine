using System.Globalization;
using RuleStudio.Api.Auth;
using RuleStudio.Api.RuleSets;
using RuleStudio.Application.Graphs;
using RuleStudio.Application.Publishing;
using RuleStudio.Domain;

namespace RuleStudio.Api.Publishing;

internal static class PublishingEndpoints
{
    private const string Json = "application/json";

    public static RouteGroupBuilder MapPublishing(this RouteGroupBuilder api)
    {
        var sets = api.MapGroup("/rule-sets/{id}")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);
        sets.MapPost("/publish", Publish)
            .RequireAuthorization(StudioPolicies.Publisher)
            .WithName("PublishRuleSet")
            .WithSummary("Publishes the draft as the next version.")
            .Accepts<PublishRequest>(Json)
            .Produces<PublishResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status502BadGateway);
        sets.MapGet("/versions/{version:int}", GetVersion)
            .WithName("GetVersion")
            .WithSummary("A version: its graph, its expression and who published it.")
            .Produces<VersionDetailResponse>();
        sets.MapPost("/versions/{version:int}/retire", Retire)
            .RequireAuthorization(StudioPolicies.Publisher)
            .WithName("RetireVersion")
            .WithSummary("Retires a version; the highest one still published is active then.")
            .Accepts<RetireRequest>(Json)
            .Produces<RetireResponse>()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge);
        sets.MapPost("/versions/{version:int}/restore", Restore)
            .RequireAuthorization(StudioPolicies.Editor)
            .WithName("RestoreVersion")
            .WithSummary("Copies a version's graph into the draft, replacing it.")
            .Produces<DraftResponse>()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithEntityTag()
            .WithIfMatch(required: false);
        sets.MapPost("/archive", Archive)
            .RequireAuthorization(StudioPolicies.Publisher)
            .WithName("ArchiveRuleSet")
            .WithSummary("Retires every version and archives the rule set.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status409Conflict);
        return api;
    }

    private static async Task<IResult> Publish(
        string id, HttpRequest request, PublishService service, CancellationToken ct)
    {
        var (body, problem) = await JsonRequest.ReadAsync<PublishRequest>(request, ct).ConfigureAwait(false);
        if (body is null)
        {
            return problem!;
        }

        return RuleSetEndpoints.Answer(
            await service.PublishAsync(id, body, ct).ConfigureAwait(false),
            version => TypedResults.Created(
                string.Create(CultureInfo.InvariantCulture, $"/api/v1/rule-sets/{id}/versions/{version}"),
                new PublishResponse(version)));
    }

    private static async Task<IResult> GetVersion(
        string id, int version, VersionService service, CancellationToken ct) =>
        RuleSetEndpoints.Answer(await service.GetAsync(id, version, ct).ConfigureAwait(false), Version);

    private static async Task<IResult> Retire(
        string id, int version, HttpRequest request, VersionService service, CancellationToken ct)
    {
        var (body, problem) = await JsonRequest.ReadAsync<RetireRequest>(request, ct).ConfigureAwait(false);
        return body is null
            ? problem!
            : RuleSetEndpoints.Answer(
                await service.RetireAsync(id, version, body, ct).ConfigureAwait(false),
                retired => TypedResults.Ok(new RetireResponse(retired.ActiveVersion)));
    }

    private static async Task<IResult> Restore(
        string id,
        int version,
        HttpRequest request,
        HttpResponse response,
        VersionService service,
        CancellationToken ct)
    {
        var ifMatch = request.Headers.IfMatch.ToString();
        var result = await service.RestoreAsync(id, version, ifMatch.Length == 0 ? null : ifMatch, ct)
            .ConfigureAwait(false);
        return RuleSetEndpoints.Answer(result, draft => RuleSetEndpoints.Draft(response, draft));
    }

    private static async Task<IResult> Archive(string id, VersionService service, CancellationToken ct) =>
        RuleSetEndpoints.Answer(
            await service.ArchiveAsync(id, ct).ConfigureAwait(false), _ => TypedResults.NoContent());

    // An expression can nest deeper than the serializer's default allows.
    private static IResult Version(RuleSetVersion version) => TypedResults.Json(
        new VersionDetailResponse(
            version.Version,
            version.Status.ToString(),
            version.ContextSchema,
            version.EvaluationMode,
            version.Graph,
            version.Expression,
            version.Comment,
            version.PublishedBy,
            version.PublishedAt,
            version.RetiredBy,
            version.RetiredAt),
        ExpressionBuilder.SerializerOptions);
}
