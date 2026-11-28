using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace RulesEngine.Infrastructure.Tests;

public sealed class WatcherShutdownTests
{
    // A host can be stopped by two callers at once: StopAsync also ends Run, which stops and then disposes the host.
    // The slower caller then reaches a watcher that is already disposed. WebApplicationFactory does exactly this.
    [Fact]
    public async Task A_stop_that_arrives_after_the_host_was_disposed_does_nothing()
    {
        using var folder = new RuleSetFolder();
        using var logs = new ListLoggerProvider();
        folder.Write("loan.json", RuleSetFolder.Json("loan", 1));
        var host = RuleSetHost.Build(folder.Root, logs);
        await host.StartAsync(TestContext.Current.CancellationToken);
        var watcher = host.Services.GetServices<IHostedService>().OfType<RuleSetWatcher>().Single();
        await host.StopAsync(TestContext.Current.CancellationToken);
        host.Dispose();

        await watcher.StopAsync(TestContext.Current.CancellationToken);
    }
}
