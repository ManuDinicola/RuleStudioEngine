using System.Net;
using System.Text;

namespace RuleStudio.Api.Tests.Engine;

/// <summary>An engine that answers whatever the test says, and keeps what it was sent.</summary>
internal sealed class StubEngine(
    Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> answer) : HttpMessageHandler
{
    private readonly List<string?> _authorizations = [];

    public IReadOnlyList<string?> Authorizations => _authorizations;

    public static StubEngine Answering(HttpStatusCode status, string body, string mediaType = "application/json") =>
        new((_, _) => Task.FromResult(Response(status, body, mediaType)));

    public static HttpResponseMessage Response(
        HttpStatusCode status, string body, string mediaType = "application/json") =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, mediaType) };

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        lock (_authorizations)
        {
            _authorizations.Add(
                request.Headers.TryGetValues("Authorization", out var values) ? string.Join(',', values) : null);
        }

        return answer(request, cancellationToken);
    }
}
