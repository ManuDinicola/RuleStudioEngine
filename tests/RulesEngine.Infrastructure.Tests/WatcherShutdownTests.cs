using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RulesEngine.Infrastructure.Configuration;
using RulesEngine.Infrastructure.Files;
using RulesEngine.Infrastructure.Postgres;
using RulesEngine.Rules;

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

    [Fact]
    public async Task A_stop_of_the_postgres_listener_after_the_host_was_disposed_does_nothing()
    {
        var builder = Host.CreateEmptyApplicationBuilder(null);
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["RulesEngine:RuleSetSource"] = "Postgres",

            // Nothing listens there: the listener keeps retrying while the host runs.
            ["ConnectionStrings:RulesEngine"] = "Host=127.0.0.1;Port=1;Database=rules;Timeout=1",
        });
        builder.Services.AddRules(typeof(MinimumAgeRule).Assembly);
        builder.Services.AddRuleSets(builder.Configuration);
        var host = builder.Build();
        await host.StartAsync(TestContext.Current.CancellationToken);
        var listener = host.Services.GetServices<IHostedService>().OfType<PostgresRuleSetListener>().Single();
        await host.StopAsync(TestContext.Current.CancellationToken);
        host.Dispose();

        await listener.StopAsync(TestContext.Current.CancellationToken);
    }
}
