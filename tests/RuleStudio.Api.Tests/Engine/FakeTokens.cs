using System.Security.Claims;
using Microsoft.Identity.Abstractions;

namespace RuleStudio.Api.Tests.Engine;

/// <summary>Stands for Entra: hands out one app token, or fails when it has none.</summary>
internal sealed class FakeTokens(string? token) : IAuthorizationHeaderProvider
{
    public List<(string Scope, string? Scheme)> Asked { get; } = [];

    public Task<string> CreateAuthorizationHeaderForAppAsync(
        string scopes,
        AuthorizationHeaderProviderOptions? downstreamApiOptions = null,
        CancellationToken cancellationToken = default)
    {
        Asked.Add((scopes, downstreamApiOptions?.AcquireTokenOptions.AuthenticationOptionsName));
        return token is null
            ? throw new InvalidOperationException("secret details of the failure")
            : Task.FromResult($"Bearer {token}");
    }

    public Task<string> CreateAuthorizationHeaderForUserAsync(
        IEnumerable<string> scopes,
        AuthorizationHeaderProviderOptions? authorizationHeaderProviderOptions = null,
        ClaimsPrincipal? claimsPrincipal = null,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("The engine is only called with an app token.");

    public Task<string> CreateAuthorizationHeaderAsync(
        IEnumerable<string> scopes,
        AuthorizationHeaderProviderOptions? options = null,
        ClaimsPrincipal? claimsPrincipal = null,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("The engine is only called with an app token.");
}
