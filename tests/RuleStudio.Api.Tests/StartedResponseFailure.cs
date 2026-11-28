using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http;

namespace RuleStudio.Api.Tests;

/// <summary>
/// Makes <c>GET /api/v1/me</c> fail after part of the response has been sent, as a streamed response can: the handler
/// asks this for the token.
/// </summary>
internal sealed class StartedResponseFailure(Func<Exception> failure) : IAntiforgery
{
    public AntiforgeryTokenSet GetAndStoreTokens(HttpContext httpContext)
    {
        httpContext.Response.WriteAsync("partial").GetAwaiter().GetResult();
        httpContext.Response.Body.FlushAsync().GetAwaiter().GetResult();
        throw failure();
    }

    public AntiforgeryTokenSet GetTokens(HttpContext httpContext) => throw new NotSupportedException();

    public Task<bool> IsRequestValidAsync(HttpContext httpContext) => throw new NotSupportedException();

    public void SetCookieTokenAndHeader(HttpContext httpContext) => throw new NotSupportedException();

    public Task ValidateRequestAsync(HttpContext httpContext) => throw new NotSupportedException();
}
