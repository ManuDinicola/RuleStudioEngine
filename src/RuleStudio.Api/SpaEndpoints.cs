namespace RuleStudio.Api;

/// <summary>
/// The SPA (the Vite build in <c>wwwroot</c>): its files as they are, and <c>index.html</c> for every other path
/// without a file extension, so that the SPA's own routes load it. The host's own prefixes never fall back to it:
/// what they do not map is 404 <c>not-found</c>. So is a missing file, for anyone: without an endpoint of its own, the
/// fallback policy would challenge an anonymous request for <c>/favicon.ico</c> or a script of an earlier build.
/// </summary>
internal static class SpaEndpoints
{
    public static IEndpointRouteBuilder MapSpa(this IEndpointRouteBuilder app)
    {
        foreach (var prefix in StudioPaths.Reserved)
        {
            var notFound = app.MapFallback($"{prefix}/{{**path}}", () => StudioProblems.NotFound());

            // An unknown API path is the API's: the fallback policy (Viewer) applies, as for every API endpoint.
            if (prefix != StudioPaths.Api)
            {
                notFound.AllowAnonymous();
            }
        }

        app.MapFallback("{*path:file}", () => StudioProblems.NotFound()).AllowAnonymous();
        // Ids may hold dots (loan.eligibility): under these pages the last segment is an id, not a file name.
        app.MapFallbackToFile("/rule-sets/{*path}", "index.html").AllowAnonymous();
        app.MapFallbackToFile("/conditions/{*path}", "index.html").AllowAnonymous();
        app.MapFallbackToFile("index.html").AllowAnonymous();
        return app;
    }
}
