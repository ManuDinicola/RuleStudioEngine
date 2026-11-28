using RuleStudio.Api.Auth;
using RuleStudio.Application.Conditions;

namespace RuleStudio.Api.Conditions;

/// <summary>The no-code conditions.</summary>
internal static class ConditionEndpoints
{
    private const string Json = "application/json";

    public static RouteGroupBuilder MapConditions(this RouteGroupBuilder api)
    {
        var conditions = api.MapGroup("/conditions")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
        conditions.MapGet("", List)
            .WithName("ListConditions")
            .WithSummary("The conditions, with the content of their latest versions.")
            .Produces<IReadOnlyList<ConditionItem>>();
        conditions.MapPost("", Create)
            .RequireAuthorization(StudioPolicies.Editor)
            .WithName("CreateCondition")
            .WithSummary("Creates a condition with version 1.")
            .Accepts<NewCondition>(Json)
            .Produces<ConditionDetailResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status502BadGateway);
        conditions.MapGet("/{id}", Get)
            .WithName("GetCondition")
            .WithSummary("A condition and its versions.")
            .Produces<ConditionDetailResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);
        conditions.MapPost("/{id}/versions", AddVersion)
            .RequireAuthorization(StudioPolicies.Editor)
            .WithName("CreateConditionVersion")
            .WithSummary("Saves a new version, and the name and description.")
            .Accepts<NewConditionVersion>(Json)
            .Produces<ConditionDetailResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status502BadGateway);
        conditions.MapGet("/{id}/usages", Usages)
            .WithName("GetConditionUsages")
            .WithSummary("The drafts and rule set versions that use the condition.")
            .Produces<IReadOnlyList<ConditionUsage>>()
            .ProducesProblem(StatusCodes.Status404NotFound);
        conditions.MapPost("/{id}/evaluate", Evaluate)
            .WithName("EvaluateCondition")
            .WithSummary("Tries a definition, saved or not, on a context.")
            .Accepts<ConditionTest>(Json)
            .Produces<ConditionTestOutcome>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status502BadGateway);
        conditions.MapPost("/{id}/archive", Archive)
            .RequireAuthorization(StudioPolicies.Editor)
            .WithName("ArchiveCondition")
            .WithSummary("Archives a condition that no published rule set version uses.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
        return api;
    }

    private static async Task<IResult> List(
        ConditionService service,
        CancellationToken ct,
        string? contextSchema = null,
        bool includeArchived = false)
    {
        var result = await service.ListAsync(contextSchema, includeArchived, ct).ConfigureAwait(false);
        return Answer(result, TypedResults.Ok);
    }

    private static async Task<IResult> Create(HttpRequest request, ConditionService service, CancellationToken ct)
    {
        var (body, problem) = await JsonRequest.ReadAsync<NewCondition>(request, ct).ConfigureAwait(false);
        return body is null
            ? problem!
            : Answer(await service.CreateAsync(body, ct).ConfigureAwait(false), Created);
    }

    private static async Task<IResult> Get(string id, ConditionService service, CancellationToken ct) =>
        Answer(await service.GetAsync(id, ct).ConfigureAwait(false), detail => TypedResults.Ok(Response(detail)));

    private static async Task<IResult> AddVersion(
        string id, HttpRequest request, ConditionService service, CancellationToken ct)
    {
        var (body, problem) = await JsonRequest.ReadAsync<NewConditionVersion>(request, ct).ConfigureAwait(false);
        return body is null
            ? problem!
            : Answer(await service.AddVersionAsync(id, body, ct).ConfigureAwait(false), Created);
    }

    private static async Task<IResult> Usages(string id, ConditionService service, CancellationToken ct) =>
        Answer(await service.GetUsagesAsync(id, ct).ConfigureAwait(false), TypedResults.Ok);

    private static async Task<IResult> Evaluate(
        string id, HttpRequest request, ConditionService service, CancellationToken ct)
    {
        var (body, problem) = await JsonRequest.ReadAsync<ConditionTest>(request, ct).ConfigureAwait(false);
        return body is null
            ? problem!
            : Answer(await service.EvaluateAsync(id, body, ct).ConfigureAwait(false), TypedResults.Ok);
    }

    private static async Task<IResult> Archive(string id, ConditionService service, CancellationToken ct) =>
        Answer(await service.ArchiveAsync(id, ct).ConfigureAwait(false), _ => TypedResults.NoContent());

    private static IResult Answer<T>(ConditionResult<T> result, Func<T, IResult> success) => result.Error switch
    {
        ConditionError.None => success(result.Value!),
        ConditionError.Invalid => StudioProblems.RequestInvalid(result.Detail),
        ConditionError.NotFound => StudioProblems.NotFound(result.Detail),
        ConditionError.Conflict => StudioProblems.Conflict(result.Detail),
        ConditionError.DefinitionInvalid => StudioProblems.GraphInvalid(
            "The engine rejects the condition.", ("problems", result.Problems)),
        ConditionError.ContextInvalid => StudioProblems.ContextInvalid(null, ("errors", result.ContextErrors)),
        _ => throw new InvalidOperationException($"Unknown condition error {result.Error}."),
    };

    private static IResult Created(ConditionDetail detail) =>
        TypedResults.Created($"/api/v1/conditions/{detail.Item.Id}", Response(detail));

    private static ConditionDetailResponse Response(ConditionDetail detail)
    {
        var item = detail.Item;
        return new ConditionDetailResponse(
            item.Id,
            item.Name,
            item.Description,
            item.ContextSchema,
            item.LatestVersion,
            item.Match,
            item.Clauses,
            item.UsedBy,
            item.Archived,
            detail.Versions);
    }
}
