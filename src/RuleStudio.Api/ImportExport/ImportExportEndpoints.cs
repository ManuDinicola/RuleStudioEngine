using RuleStudio.Api.Auth;
using RuleStudio.Api.RuleSets;
using RuleStudio.Application.Graphs;
using RuleStudio.Application.ImportExport;

namespace RuleStudio.Api.ImportExport;

/// <summary>Export and import in the SPEC 1 format.</summary>
internal static class ImportExportEndpoints
{
    private const string Json = "application/json";

    public static RouteGroupBuilder MapImportExport(this RouteGroupBuilder api)
    {
        var sets = api.MapGroup("/rule-sets")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
        sets.MapPost("/import", Import)
            .RequireAuthorization(StudioPolicies.Editor)
            .WithName("ImportRuleSet")
            .WithSummary("Creates a rule set with a draft from a SPEC 1 definition.")
            .Accepts<ImportRequest>(Json)
            .Produces<RuleSetDetailResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status502BadGateway);
        sets.MapGet("/{id}/export", Export)
            .WithName("ExportRuleSet")
            .WithSummary("A version as a SPEC 1 definition, conditions inline; without a number, the active one.")
            .Produces<RuleSetExport>()
            .ProducesProblem(StatusCodes.Status404NotFound);
        return api;
    }

    private static async Task<IResult> Import(HttpRequest request, ImportService service, CancellationToken ct)
    {
        // An expression nests deeper than anything else sent to Studio, and an export must be importable.
        var (body, problem) = await JsonRequest
            .ReadAsync<ImportRequest>(request, ct, ExpressionBuilder.SerializerOptions)
            .ConfigureAwait(false);
        return body is null
            ? problem!
            : RuleSetEndpoints.Answer(
                await service.ImportAsync(body, ct).ConfigureAwait(false),
                detail => TypedResults.Created(
                    $"/api/v1/rule-sets/{detail.Item.Id}", RuleSetEndpoints.Response(detail)));
    }

    private static async Task<IResult> Export(
        string id, ExportService service, CancellationToken ct, int? version = null) =>
        RuleSetEndpoints.Answer(
            await service.ExportAsync(id, version, ct).ConfigureAwait(false),
            export => TypedResults.Json(export, ExpressionBuilder.SerializerOptions));
}
