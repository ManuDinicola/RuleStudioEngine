using RuleStudio.Api.Auth;
using RuleStudio.Api.RuleSets;
using RuleStudio.Application.TestCases;

namespace RuleStudio.Api.TestCases;

/// <summary>The test cases of a rule set.</summary>
internal static class TestCaseEndpoints
{
    private const string Json = "application/json";

    public static RouteGroupBuilder MapTestCases(this RouteGroupBuilder api)
    {
        var cases = api.MapGroup("/rule-sets/{id}/test-cases")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);
        cases.MapGet("", List)
            .WithName("ListTestCases")
            .WithSummary("The test cases, by name.")
            .Produces<IReadOnlyList<TestCaseItem>>();
        cases.MapPost("", Create)
            .RequireAuthorization(StudioPolicies.Editor)
            .WithName("CreateTestCase")
            .WithSummary("Creates a test case.")
            .Accepts<TestCaseInput>(Json)
            .Produces<TestCaseItem>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge);
        cases.MapPut("/{caseId}", Update)
            .RequireAuthorization(StudioPolicies.Editor)
            .WithName("UpdateTestCase")
            .WithSummary("Replaces a test case.")
            .Accepts<TestCaseInput>(Json)
            .Produces<TestCaseItem>()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge);
        cases.MapDelete("/{caseId}", Delete)
            .RequireAuthorization(StudioPolicies.Editor)
            .WithName("DeleteTestCase")
            .WithSummary("Deletes a test case.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status409Conflict);
        cases.MapPost("/run", Run)
            .WithName("RunTestCases")
            .WithSummary("Runs every test case against the draft, or against a version.")
            .Produces<TestCaseRunSummary>()
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status502BadGateway);
        return api;
    }

    private static async Task<IResult> List(string id, TestCaseService service, CancellationToken ct) =>
        RuleSetEndpoints.Answer(await service.ListAsync(id, ct).ConfigureAwait(false), TypedResults.Ok);

    private static async Task<IResult> Create(
        string id, HttpRequest request, TestCaseService service, CancellationToken ct)
    {
        var (body, problem) = await JsonRequest.ReadAsync<TestCaseInput>(request, ct).ConfigureAwait(false);
        if (body is null)
        {
            return problem!;
        }

        // No Location: there is no address that reads one test case.
        return RuleSetEndpoints.Answer(
            await service.CreateAsync(id, body, ct).ConfigureAwait(false),
            created => TypedResults.Created((string?)null, created));
    }

    private static async Task<IResult> Update(
        string id, string caseId, HttpRequest request, TestCaseService service, CancellationToken ct)
    {
        var (body, problem) = await JsonRequest.ReadAsync<TestCaseInput>(request, ct).ConfigureAwait(false);
        return body is null
            ? problem!
            : RuleSetEndpoints.Answer(
                await service.UpdateAsync(id, caseId, body, ct).ConfigureAwait(false), TypedResults.Ok);
    }

    private static async Task<IResult> Delete(
        string id, string caseId, TestCaseService service, CancellationToken ct) =>
        RuleSetEndpoints.Answer(
            await service.DeleteAsync(id, caseId, ct).ConfigureAwait(false), _ => TypedResults.NoContent());

    private static async Task<IResult> Run(
        string id, TestCaseService service, CancellationToken ct, int? version = null) =>
        RuleSetEndpoints.Answer(await service.RunAsync(id, version, ct).ConfigureAwait(false), TypedResults.Ok);
}
