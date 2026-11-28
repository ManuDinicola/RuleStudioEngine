namespace RuleStudio.Api;

/// <summary>
/// An exception after the response has started cannot become a problem. The exception handler would pass it on, and the
/// framework would then log it, message included. So it ends here: it is logged as the others are, and the connection
/// is cut, so that the client does not take what it got for the whole response. Goes right after the exception handler.
/// </summary>
internal static class StartedResponseErrors
{
    public static IApplicationBuilder UseStartedResponseErrors(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            try
            {
                await next(context);
            }
            catch (Exception exception) when (context.Response.HasStarted && !ClientLeft(context, exception))
            {
                var logger = context.RequestServices.GetRequiredService<ILogger<UnexpectedErrorHandler>>();
                UnexpectedErrorHandler.Log(logger, exception);
                context.Abort();
            }
        });

    // The exception handler deals with these itself, without logging them.
    private static bool ClientLeft(HttpContext context, Exception exception) =>
        exception is OperationCanceledException or IOException && context.RequestAborted.IsCancellationRequested;
}
