using RuleStudio.Api.RuleSets;
using RuleStudio.Application.TestRuns;

namespace RuleStudio.Api.TestRuns;

/// <summary>Test runs of a canvas graph.</summary>
internal static class TestRunEndpoints
{
    public static RouteGroupBuilder MapTestRuns(this RouteGroupBuilder api)
    {
        api.MapPost("/rule-sets/{id}/draft/test-run", Run)
            .WithName("TestRunDraft")
            .WithSummary("Evaluates a graph, saved or not, on a context: the decision and what each node did.")
            .Accepts<TestRunRequest>("application/json")
            .Produces<TestRunOutcome>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status502BadGateway);
        return api;
    }

    private static async Task<IResult> Run(
        string id, HttpRequest request, TestRunService service, CancellationToken ct)
    {
        var (body, problem) = await JsonRequest.ReadAsync<TestRunRequest>(request, ct).ConfigureAwait(false);
        return body is null
            ? problem!
            : RuleSetEndpoints.Answer(await service.RunAsync(id, body, ct).ConfigureAwait(false), TypedResults.Ok);
    }
}
