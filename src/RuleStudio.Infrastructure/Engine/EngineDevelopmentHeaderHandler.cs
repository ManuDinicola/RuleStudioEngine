namespace RuleStudio.Infrastructure.Engine;

/// <summary>Signs in to a Development engine, which believes this header. Registered only in Development.</summary>
internal sealed class EngineDevelopmentHeaderHandler : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        request.Headers.TryAddWithoutValidation("Authorization", "DevAuth RulesEngine.Studio");
        return base.SendAsync(request, cancellationToken);
    }
}
