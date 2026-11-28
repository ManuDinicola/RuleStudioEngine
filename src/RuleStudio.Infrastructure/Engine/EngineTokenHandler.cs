using Microsoft.Identity.Abstractions;
using RuleStudio.Application.Engine;

namespace RuleStudio.Infrastructure.Engine;

/// <summary>
/// Adds Studio's own (client-credentials) token to a request to the engine. Microsoft.Identity.Web caches it.
/// </summary>
/// <param name="tokens">Acquires the token.</param>
/// <param name="scope">The engine's scope.</param>
/// <param name="authenticationScheme">The scheme whose Entra app registration asks for the token.</param>
internal sealed class EngineTokenHandler(
    IAuthorizationHeaderProvider tokens, string scope, string authenticationScheme) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var options = new AuthorizationHeaderProviderOptions();
        options.AcquireTokenOptions.AuthenticationOptionsName = authenticationScheme;

        string header;
        try
        {
            header = await tokens.CreateAuthorizationHeaderForAppAsync(scope, options, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw new EngineUnavailableException("No token for the engine could be acquired.", exception);
        }

        request.Headers.TryAddWithoutValidation("Authorization", header);
        return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
    }
}
