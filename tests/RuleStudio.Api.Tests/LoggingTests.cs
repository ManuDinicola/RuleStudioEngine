using System.Net;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using RuleStudio.Api.Auth;
using RuleStudio.Application;
using RuleStudio.Application.Ports;

namespace RuleStudio.Api.Tests;

/// <summary>A message can quote request data, so no log of any category may hold one.</summary>
public sealed class LoggingTests
{
    [Fact]
    public async Task An_unexpected_error_is_logged_without_any_exception_message()
    {
        using var log = new CapturingLoggerProvider();
        await using var api = Api(log, services =>
            services.AddScoped<ICurrentUser>(_ => new ThrowingUser(Failure)));
        using var client = api.CreateClientWithoutToken("ann", StudioRoles.Viewer);

        using var response = await client.GetPathAsync("/api/v1/me");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        AssertLoggedWithoutMessages(log);
    }

    // No problem can be sent any more: the connection is cut, so that the client does not take the part for the whole.
    [Fact]
    public async Task An_error_after_the_response_started_is_logged_without_any_exception_message()
    {
        using var log = new CapturingLoggerProvider();
        await using var api = Api(log, services =>
            services.AddSingleton<IAntiforgery>(new StartedResponseFailure(Failure)));
        using var client = api.CreateClientWithoutToken("ann", StudioRoles.Viewer);

        var failure = await Record.ExceptionAsync(async () =>
        {
            using var response = await client.GetPathAsync("/api/v1/me");
        });

        Assert.NotNull(failure);
        AssertLoggedWithoutMessages(log);
    }

    private static InvalidOperationException Failure() =>
        new("SECRET-VALUE", new FormatException("INNER-SECRET"));

    private static StudioApi Api(CapturingLoggerProvider log, Action<IServiceCollection> services) =>
        new StudioApi().WithServices(services).WithServices(collection => CaptureEverything(collection, log));

    // A rule for this provider wins over the configuration's: it gets every category at every level.
    private static void CaptureEverything(IServiceCollection services, CapturingLoggerProvider log) =>
        services.AddLogging(logging => logging
            .AddProvider(log)
            .AddFilter<CapturingLoggerProvider>(null, LogLevel.Trace));

    private static void AssertLoggedWithoutMessages(CapturingLoggerProvider log)
    {
        var entries = log.Entries.ToArray();

        // The error is logged, with the types, and the capture sees the framework's own entries too.
        var error = Assert.Single(entries, entry => entry.Contains("Unexpected error:", StringComparison.Ordinal));
        Assert.Contains(typeof(InvalidOperationException).FullName!, error, StringComparison.Ordinal);
        Assert.Contains(typeof(FormatException).FullName!, error, StringComparison.Ordinal);
        Assert.Contains(entries, entry => entry.StartsWith("Microsoft.AspNetCore.", StringComparison.Ordinal));
        Assert.DoesNotContain(entries, entry => entry.Contains("SECRET", StringComparison.Ordinal));
    }
}
