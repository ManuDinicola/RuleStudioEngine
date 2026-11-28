using Microsoft.AspNetCore.Antiforgery;

namespace RuleStudio.Api.Security;

/// <summary>
/// Every API call that is not GET, HEAD or OPTIONS must send the token of <c>GET /api/v1/me</c>
/// (<c>antiforgeryToken</c>) in the <see cref="HeaderName"/> header, together with the antiforgery cookie that call
/// set; otherwise it gets 400 <c>request-invalid</c>. The token belongs to the signed-in user. It runs after
/// authorisation, so a caller without the role gets 401 or 403 first.
/// </summary>
internal static class ApiAntiforgery
{
    public const string HeaderName = "X-XSRF-TOKEN";

    public static IServiceCollection AddApiAntiforgery(this IServiceCollection services, IHostEnvironment environment) =>
        services.AddAntiforgery(options =>
        {
            options.HeaderName = HeaderName;

            // The header only: the check never reads a request body.
            options.SuppressReadingTokenFromFormBody = true;
            options.Cookie.Name = "RuleStudio.Antiforgery";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Strict;

            // Development may run on plain http://localhost, where a Secure-only cookie makes antiforgery throw.
            options.Cookie.SecurePolicy = environment.IsDevelopment()
                ? CookieSecurePolicy.SameAsRequest
                : CookieSecurePolicy.Always;
        });

    public static IApplicationBuilder UseApiAntiforgery(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            var method = context.Request.Method;
            var reads = HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method);
            if (!reads
                && StudioPaths.IsApi(context.Request)
                && !await context.RequestServices.GetRequiredService<IAntiforgery>().IsRequestValidAsync(context))
            {
                await StudioProblems.RequestInvalid($"The {HeaderName} header is missing or invalid.")
                    .ExecuteAsync(context);
                return;
            }

            await next(context);
        });
}
