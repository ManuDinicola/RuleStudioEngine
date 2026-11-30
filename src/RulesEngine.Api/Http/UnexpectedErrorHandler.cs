using Microsoft.AspNetCore.Diagnostics;
using RulesEngine.Api.Evaluations;
using RulesEngine.Application.Validation;

namespace RulesEngine.Api.Http;

/// <summary>Turns any unhandled exception into problem details, without its details.</summary>
internal sealed class UnexpectedErrorHandler(ILogger<UnexpectedErrorHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        IResult problem;
        if (exception is BadHttpRequestException badRequest)
        {
            problem = badRequest.StatusCode == StatusCodes.Status413PayloadTooLarge
                ? ApiProblems.PayloadTooLarge()
                // The server's status is kept, for example 408 for a body sent too slowly.
                : ApiProblems.RequestInvalid(
                    [new ValidationError("", "the request could not be read")], badRequest.StatusCode);
        }
        else
        {
            EvaluationLog.Unexpected(logger, SafeExceptionText.Describe(exception));
            problem = ApiProblems.InternalError();
        }

        await problem.ExecuteAsync(httpContext).ConfigureAwait(false);
        return true;
    }
}
