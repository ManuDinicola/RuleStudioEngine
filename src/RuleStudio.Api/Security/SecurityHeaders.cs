namespace RuleStudio.Api.Security;

/// <summary>
/// Headers on every response, files of the SPA and errors included. No response of the API may be stored: it can hold
/// test contexts, which may be personal data. Outside Development, HTTPS responses also carry
/// HSTS, except for <c>localhost</c>. They are set as the response starts: the exception handler clears the headers
/// set before it, so <c>UseHsts</c> would leave error responses without HSTS.
/// </summary>
internal static class SecurityHeaders
{
    /// <summary>
    /// The SPA's scripts come from this site only: no inline script, no <c>eval</c>. Inline <em>styles</em> are
    /// allowed, because React Flow and Tailwind-driven components set <c>style</c> attributes and Monaco adds
    /// <c>&lt;style&gt;</c> elements. Monaco's web workers are bundled with the SPA; they may also be started from
    /// <c>blob:</c> URLs. Fonts and images may be <c>data:</c> URLs (Monaco's codicon font, inline SVG icons).
    /// </summary>
    public const string ContentSecurityPolicy =
        "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob:; "
        + "font-src 'self' data:; connect-src 'self'; worker-src 'self' blob:; object-src 'none'; base-uri 'self'; "
        + "form-action 'self'; frame-ancestors 'none'";

    private const string StrictTransportSecurity = "max-age=31536000; includeSubDomains";

    // A browser told to use only HTTPS for these would refuse every other local site over HTTP.
    private static readonly string[] LocalHosts = ["localhost", "127.0.0.1", "[::1]"];

    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app, IHostEnvironment environment)
    {
        var useHsts = !environment.IsDevelopment();
        return app.Use((context, next) =>
        {
            context.Response.OnStarting(() =>
            {
                var headers = context.Response.Headers;
                headers.ContentSecurityPolicy = ContentSecurityPolicy;
                headers.XContentTypeOptions = "nosniff";
                headers["Referrer-Policy"] = "no-referrer";
                if (StudioPaths.IsApi(context.Request))
                {
                    headers.CacheControl = "no-store";
                }

                if (useHsts
                    && context.Request.IsHttps
                    && !LocalHosts.Contains(context.Request.Host.Host, StringComparer.OrdinalIgnoreCase))
                {
                    headers.StrictTransportSecurity = StrictTransportSecurity;
                }

                return Task.CompletedTask;
            });
            return next(context);
        });
    }
}
