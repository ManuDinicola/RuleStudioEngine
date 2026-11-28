using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace RuleStudio.Api.Tests;

public sealed class ProblemTests
{
    // Plan ruling R5, plus the two the host itself answers.
    public static TheoryData<string, int, Func<IResult>> All => new()
    {
        { "request-invalid", 400, () => StudioProblems.RequestInvalid() },
        { "context-invalid", 400, () => StudioProblems.ContextInvalid() },
        { "unauthorized", 401, () => StudioProblems.Unauthorized() },
        { "forbidden", 403, () => StudioProblems.Forbidden() },
        { "four-eyes-required", 403, () => StudioProblems.FourEyesRequired() },
        { "not-found", 404, () => StudioProblems.NotFound() },
        { "conflict", 409, () => StudioProblems.Conflict() },
        { "draft-conflict", 409, () => StudioProblems.DraftConflict() },
        { "payload-too-large", 413, () => StudioProblems.PayloadTooLarge() },
        { "graph-invalid", 422, () => StudioProblems.GraphInvalid() },
        { "tests-failed", 422, () => StudioProblems.TestsFailed() },
        { "tests-required", 422, () => StudioProblems.TestsRequired() },
        { "import-invalid", 422, () => StudioProblems.ImportInvalid() },
        { "precondition-required", 428, () => StudioProblems.PreconditionRequired() },
        { "internal-error", 500, () => StudioProblems.InternalError() },
        { "engine-unavailable", 502, () => StudioProblems.EngineUnavailable() },
    };

    [Theory]
    [MemberData(nameof(All))]
    public void Each_problem_has_its_type_status_and_a_title(string type, int status, Func<IResult> create)
    {
        var problem = Assert.IsType<ProblemHttpResult>(create());

        Assert.Equal(type, problem.ProblemDetails.Type);
        Assert.Equal(status, problem.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(problem.ProblemDetails.Title));
    }

    [Fact]
    public void A_problem_carries_its_detail_and_extensions()
    {
        string[] problems = ["p1"];

        var problem = Assert.IsType<ProblemHttpResult>(
            StudioProblems.GraphInvalid("The graph has errors.", ("problems", problems)));

        Assert.Equal("The graph has errors.", problem.ProblemDetails.Detail);
        Assert.Same(problems, problem.ProblemDetails.Extensions["problems"]);
    }

    [Theory]
    [InlineData(StatusCodes.Status400BadRequest, "request-invalid")]
    [InlineData(StatusCodes.Status408RequestTimeout, "request-invalid")]
    [InlineData(StatusCodes.Status413PayloadTooLarge, "payload-too-large")]
    [InlineData(StatusCodes.Status500InternalServerError, "internal-error")]
    public async Task An_exception_becomes_a_problem_without_its_message(int status, string type)
    {
        var services = new ServiceCollection().AddLogging().AddProblemDetails().BuildServiceProvider();
        var context = new DefaultHttpContext { RequestServices = services };
        using var body = new MemoryStream();
        context.Response.Body = body;
        Exception exception = status == StatusCodes.Status500InternalServerError
            ? new InvalidOperationException("SECRET-VALUE")
            : new BadHttpRequestException("SECRET-VALUE", status);

        var handled = await new UnexpectedErrorHandler(NullLogger<UnexpectedErrorHandler>.Instance)
            .TryHandleAsync(context, exception, TestContext.Current.CancellationToken);

        Assert.True(handled);
        Assert.Equal(status, context.Response.StatusCode);
        var problem = JsonElement.Parse(body.ToArray());
        Assert.Equal(type, problem.GetProperty("type").GetString());
        Assert.DoesNotContain("SECRET", problem.GetRawText(), StringComparison.Ordinal);
    }
}
