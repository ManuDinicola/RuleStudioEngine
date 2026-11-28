using System.Net;

namespace RuleStudio.Api.Tests.Engine;

/// <summary>
/// Answers the calls MSAL makes to get an app token, so that no test reaches Microsoft. Give it a null token to
/// have the token request refused.
/// </summary>
internal sealed class FakeEntra(string? token) : HttpMessageHandler
{
    private const string Tenant = "https://login.invalid/11111111-2222-3333-4444-555555555555";

    private readonly List<(string Url, string Body)> _requests = [];

    public IReadOnlyList<(string Url, string Body)> Requests => _requests;

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var url = request.RequestUri!.AbsoluteUri;
        var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
        lock (_requests)
        {
            _requests.Add((url, body));
        }

        if (url.Contains("/discovery/instance", StringComparison.Ordinal))
        {
            return Json(HttpStatusCode.OK, $$"""
                { "tenant_discovery_endpoint": "{{Tenant}}/v2.0/.well-known/openid-configuration",
                  "metadata": [ { "preferred_network": "login.invalid", "preferred_cache": "login.invalid",
                                  "aliases": [ "login.invalid" ] } ] }
                """);
        }

        if (url.Contains("/.well-known/openid-configuration", StringComparison.Ordinal))
        {
            return Json(HttpStatusCode.OK, $$"""
                { "authorization_endpoint": "{{Tenant}}/oauth2/v2.0/authorize",
                  "token_endpoint": "{{Tenant}}/oauth2/v2.0/token",
                  "issuer": "{{Tenant}}/v2.0" }
                """);
        }

        return token is null
            ? Json(HttpStatusCode.BadRequest, """{ "error": "invalid_client", "error_description": "refused" }""")
            : Json(HttpStatusCode.OK, $$"""
                { "access_token": "{{token}}", "token_type": "Bearer", "expires_in": 3600 }
                """);
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        StubEngine.Response(status, body);
}
