namespace RuleStudio.Api.Security;

/// <summary>
/// Headers on every response, files of the SPA and errors included. Outside Development, HTTPS responses also carry
/// HSTS (<c>UseHsts</c>; it leaves out <c>localhost</c>).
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

    public static IServiceCollection AddSecurityHeaders(this IServiceCollection services) =>
        services.AddHsts(options =>
        {
            options.MaxAge = TimeSpan.FromDays(365);
            options.IncludeSubDomains = true;
        });

    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app, IHostEnvironment environment)
    {
        app.Use((context, next) =>
        {
            context.Response.OnStarting(() =>
            {
                var headers = context.Response.Headers;
                headers.ContentSecurityPolicy = ContentSecurityPolicy;
                headers.XContentTypeOptions = "nosniff";
                headers["Referrer-Policy"] = "no-referrer";
                return Task.CompletedTask;
            });
            return next(context);
        });

        if (!environment.IsDevelopment())
        {
            app.UseHsts();
        }

        return app;
    }
}
