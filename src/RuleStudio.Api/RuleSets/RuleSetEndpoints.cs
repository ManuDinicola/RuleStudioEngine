using Microsoft.AspNetCore.Http.HttpResults;
using RuleStudio.Api.Auth;
using RuleStudio.Application.Publishing;
using RuleStudio.Application.RuleSets;
using RuleStudio.Domain;

namespace RuleStudio.Api.RuleSets;

/// <summary>Rule sets and their drafts.</summary>
internal static class RuleSetEndpoints
{
    private const string Json = "application/json";

    public static RouteGroupBuilder MapRuleSets(this RouteGroupBuilder api)
    {
        var sets = api.MapGroup("/rule-sets")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
        sets.MapGet("", List)
            .WithName("ListRuleSets")
            .WithSummary("The rule sets and their state.")
            .Produces<IReadOnlyList<RuleSetListItem>>();
        sets.MapPost("", Create)
            .RequireAuthorization(StudioPolicies.Editor)
            .WithName("CreateRuleSet")
            .WithSummary("Creates a rule set with an empty draft.")
            .Accepts<NewRuleSet>(Json)
            .Produces<RuleSetDetailResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge)
            .ProducesProblem(StatusCodes.Status502BadGateway);
        sets.MapGet("/{id}", Get)
            .WithName("GetRuleSet")
            .WithSummary("A rule set and its versions.")
            .Produces<RuleSetDetailResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);
        sets.MapDelete("/{id}", Delete)
            .RequireAuthorization(StudioPolicies.Editor)
            .WithName("DeleteRuleSet")
            .WithSummary("Deletes a rule set that was never published.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
        sets.MapGet("/{id}/draft", GetDraft)
            .WithName("GetDraft")
            .WithSummary("The draft, with its entity tag; without a stored draft, what a new one starts from.")
            .Produces<DraftResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithEntityTag();
        sets.MapPut("/{id}/draft", SaveDraft)
            .RequireAuthorization(StudioPolicies.Editor)
            .WithName("SaveDraft")
            .WithSummary("Saves the draft. The body is the canvas graph; If-Match is the draft's entity tag.")
            .Accepts<CanvasGraph>(Json)
            .Produces<DraftResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge)
            .ProducesProblem(StatusCodes.Status428PreconditionRequired)
            .WithEntityTag()
            .WithIfMatch(required: true);
        sets.MapDelete("/{id}/draft", DiscardDraft)
            .RequireAuthorization(StudioPolicies.Editor)
            .WithName("DiscardDraft")
            .WithSummary("Discards the draft.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithIfMatch(required: false);
        return api;
    }

    private static async Task<IResult> List(
        RuleSetService service,
        CancellationToken ct,
        string? search = null,
        string? contextSchema = null,
        bool includeArchived = false)
    {
        var result = await service.ListAsync(new RuleSetFilter(search, contextSchema, includeArchived), ct)
            .ConfigureAwait(false);
        return Answer(result, TypedResults.Ok);
    }

    private static async Task<IResult> Create(HttpRequest request, RuleSetService service, CancellationToken ct)
    {
        var (body, problem) = await JsonRequest.ReadAsync<NewRuleSet>(request, ct).ConfigureAwait(false);
        if (body is null)
        {
            return problem!;
        }

        var result = await service.CreateAsync(body, ct).ConfigureAwait(false);
        return Answer(
            result,
            detail => TypedResults.Created($"/api/v1/rule-sets/{detail.Item.Id}", Response(detail)));
    }

    private static async Task<IResult> Get(
        string id, RuleSetService service, BrokenVersionCheck check, CancellationToken ct)
    {
        var result = await service.GetAsync(id, ct).ConfigureAwait(false);
        var broken = result.Value is { } found
            ? await check.FindAsync(id, found.Versions, ct).ConfigureAwait(false)
            : null;
        return Answer(result, detail => TypedResults.Ok(Response(detail, broken)));
    }

    private static async Task<IResult> Delete(string id, RuleSetService service, CancellationToken ct) =>
        Answer(await service.DeleteAsync(id, ct).ConfigureAwait(false), _ => TypedResults.NoContent());

    private static async Task<IResult> GetDraft(
        string id, HttpResponse response, RuleSetService service, CancellationToken ct) =>
        Answer(await service.GetDraftAsync(id, ct).ConfigureAwait(false), draft => Draft(response, draft));

    private static async Task<IResult> SaveDraft(
        string id, HttpRequest request, HttpResponse response, RuleSetService service, CancellationToken ct)
    {
        var ifMatch = request.Headers.IfMatch.ToString();
        if (ifMatch.Length == 0)
        {
            return StudioProblems.PreconditionRequired();
        }

        var (graph, problem) = await JsonRequest.ReadAsync<CanvasGraph>(request, ct).ConfigureAwait(false);
        if (graph is null)
        {
            return problem!;
        }

        var result = await service.SaveDraftAsync(id, graph, ifMatch, ct).ConfigureAwait(false);
        return Answer(result, draft => Draft(response, draft));
    }

    private static async Task<IResult> DiscardDraft(
        string id, HttpRequest request, RuleSetService service, CancellationToken ct)
    {
        var ifMatch = request.Headers.IfMatch.ToString();
        var result = await service.DiscardDraftAsync(id, ifMatch.Length == 0 ? null : ifMatch, ct)
            .ConfigureAwait(false);
        return Answer(result, _ => TypedResults.NoContent());
    }

    /// <summary>The answer of the operations on a rule set, its draft and its test cases.</summary>
    internal static IResult Answer<T>(RuleSetResult<T> result, Func<T, IResult> success) => result.Error switch
    {
        RuleSetError.None => success(result.Value!),
        RuleSetError.Invalid => result.Problems is { } problems
            ? StudioProblems.RequestInvalid(result.Detail, ("problems", problems))
            : StudioProblems.RequestInvalid(result.Detail),
        RuleSetError.NotFound => StudioProblems.NotFound(result.Detail),
        RuleSetError.Conflict => StudioProblems.Conflict(result.Detail),
        RuleSetError.DraftConflict => StudioProblems.DraftConflict(result.Detail),
        RuleSetError.GraphInvalid => StudioProblems.GraphInvalid(result.Detail, ("problems", result.Problems)),
        RuleSetError.ContextInvalid => StudioProblems.ContextInvalid(
            result.Detail, ("errors", result.ContextErrors)),
        RuleSetError.TestsFailed => StudioProblems.TestsFailed(result.Detail, ("results", result.TestRun!.Results)),
        RuleSetError.TestsRequired => StudioProblems.TestsRequired(result.Detail),
        RuleSetError.FourEyesRequired => StudioProblems.FourEyesRequired(result.Detail),
        RuleSetError.ImportInvalid => StudioProblems.ImportInvalid(result.Detail, ("problems", result.Problems)),
        _ => throw new InvalidOperationException($"Unknown rule set error {result.Error}."),
    };

    internal static Ok<DraftResponse> Draft(HttpResponse response, DraftState draft)
    {
        response.Headers.ETag = draft.ETag;
        return TypedResults.Ok(new DraftResponse(
            draft.Graph, draft.BasedOnVersion, draft.UpdatedAt, draft.UpdatedBy, draft.Exists));
    }

    internal static RuleSetDetailResponse Response(RuleSetDetail detail, IReadOnlySet<int>? broken = null)
    {
        var item = detail.Item;
        return new RuleSetDetailResponse(
            item.Id,
            item.Name,
            item.Description,
            item.ContextSchema,
            item.ActiveVersion,
            item.HasDraft,
            item.DraftUpdatedBy,
            item.DraftUpdatedAt,
            item.LastPublishedBy,
            item.LastPublishedAt,
            item.Archived,

            [.. detail.Versions.Select(version => new RuleSetVersionResponse(
                version.Version,
                version.Status.ToString(),
                version.PublishedBy,
                version.PublishedAt,
                version.Comment,
                broken?.Contains(version.Version) == true))]);
    }
}
