using RuleStudio.Api.RuleSets;
using RuleStudio.Application.Validation;
using RuleStudio.Domain;

namespace RuleStudio.Api.Validation;

/// <summary>Validation of a canvas graph.</summary>
internal static class ValidationEndpoints
{
    public static RouteGroupBuilder MapValidation(this RouteGroupBuilder api)
    {
        api.MapPost("/rule-sets/{id}/draft/validate", Validate)
            .WithName("ValidateDraft")
            .WithSummary("The problems of a graph, saved or not. The body is the canvas graph.")
            .Accepts<CanvasGraph>("application/json")
            .Produces<ValidateResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge)
            .ProducesProblem(StatusCodes.Status502BadGateway);
        return api;
    }

    private static async Task<IResult> Validate(
        string id, HttpRequest request, GraphValidationService service, CancellationToken ct)
    {
        var (graph, problem) = await JsonRequest.ReadAsync<CanvasGraph>(request, ct).ConfigureAwait(false);
        return graph is null
            ? problem!
            : RuleSetEndpoints.Answer(
                await service.ValidateDraftAsync(id, graph, ct).ConfigureAwait(false),
                problems => TypedResults.Ok(new ValidateResponse(problems)));
    }
}
