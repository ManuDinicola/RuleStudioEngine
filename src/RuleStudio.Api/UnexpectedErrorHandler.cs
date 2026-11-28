using System.Text;
using Microsoft.AspNetCore.Diagnostics;

namespace RuleStudio.Api;

/// <summary>Turns any unhandled exception into problem details, without its message.</summary>
internal sealed partial class UnexpectedErrorHandler(ILogger<UnexpectedErrorHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        IResult problem;
        if (exception is BadHttpRequestException badRequest)
        {
            // Unreadable or too large bodies, and (ThrowOnBadRequest) parameters that cannot be bound. The server's
            // status is kept, for example 408 for a body sent too slowly.
            problem = badRequest.StatusCode == StatusCodes.Status413PayloadTooLarge
                ? StudioProblems.PayloadTooLarge()
                : StudioProblems.Create(
                    badRequest.StatusCode, "request-invalid", "The request is invalid.", "The request could not be read.");
        }
        else
        {
            Unexpected(logger, Describe(exception));
            problem = StudioProblems.InternalError();
        }

        await problem.ExecuteAsync(httpContext).ConfigureAwait(false);
        return true;
    }

    // A message can quote request data (a test context, say), which must never be logged: types and stacks only.
    private static string Describe(Exception exception)
    {
        var text = new StringBuilder();
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (text.Length > 0)
            {
                text.AppendLine().Append("caused by ");
            }

            text.Append(current.GetType().FullName).AppendLine().Append(current.StackTrace);
        }

        return text.ToString();
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Unexpected error: {Failure}")]
    private static partial void Unexpected(ILogger logger, string failure);
}
