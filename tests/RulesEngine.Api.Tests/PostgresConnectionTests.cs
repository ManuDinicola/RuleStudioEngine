using System.Net;
using static RulesEngine.Api.Tests.PostgresEngine;

namespace RulesEngine.Api.Tests;

/// <summary>Q-S7 and Review Focus 5: the database goes away and comes back.</summary>
public sealed class PostgresConnectionTests(PostgresServer server)
{
    // Covers a few reconnection attempts with backoff after the database comes back.
    private static readonly TimeSpan Reconnect = TimeSpan.FromSeconds(15);

    [Fact]
    public async Task After_the_connections_are_killed_a_later_notification_is_still_served()
    {
        await using var database = await server.CreateDatabaseAsync();
        await database.AddRuleSetAsync("loan");
        await database.PublishAsync("loan", 1, Guarantor);
        using var api = Create(database.EngineConnectionString);
        await WaitUntilReadyAsync(api);
        var killed = await ListenerAsync(database, []);

        await database.KillEngineConnectionsAsync();

        // Once the engine listens again, only the notification can bring version 2: the poll is 60 s away.
        await ListenerAsync(database, [killed]);
        await database.PublishAsync("loan", 2, Blacklisted);
        await EventuallyAsync(
            async () => await ServedVersionAsync(api, "loan") == 2, Propagation, "Version 2 was not served.");
    }

    [Fact]
    public async Task While_disconnected_the_snapshot_stays_and_changes_made_meanwhile_are_loaded_after_reconnecting()
    {
        await using var database = await server.CreateDatabaseAsync();
        await database.AddRuleSetAsync("loan");
        await database.PublishAsync("loan", 1, Guarantor);
        using var api = Create(database.EngineConnectionString);
        await WaitUntilReadyAsync(api);
        await ListenerAsync(database, []);

        await database.SetEngineLoginAsync(false);
        await database.KillEngineConnectionsAsync();

        // Nobody listens: this notification is lost.
        await database.PublishAsync("loan", 2, Blacklisted);
        await Task.Delay(TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken);
        Assert.Equal(1, await ServedVersionAsync(api, "loan"));
        Assert.True(await IsReadyAsync(api));

        await database.SetEngineLoginAsync(true);

        await EventuallyAsync(
            async () => await ServedVersionAsync(api, "loan") == 2,
            Reconnect,
            "The change made while disconnected was not loaded.");
    }

    [Fact]
    public async Task With_the_database_down_at_startup_the_engine_is_alive_but_not_ready_until_it_loads()
    {
        await using var database = await server.CreateDatabaseAsync();
        await database.AddRuleSetAsync("loan");
        await database.PublishAsync("loan", 1, Guarantor);
        await database.SetEngineLoginAsync(false);
        using var api = Create(database.EngineConnectionString);

        Assert.Equal(HttpStatusCode.OK, (await api.GetAsync("/health/live")).Status);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await api.GetAsync("/health/ready")).Status);
        // Nothing is known yet, so the engine cannot say that the rule set does not exist.
        (await EvaluateAsync(api, "loan")).AssertProblem(HttpStatusCode.ServiceUnavailable, "ruleset-unavailable");

        await database.SetEngineLoginAsync(true);

        await EventuallyAsync(() => IsReadyAsync(api), Reconnect, "The engine did not become ready.");
        Assert.Equal(1, await ServedVersionAsync(api, "loan"));
    }

    [Fact]
    public async Task An_unreachable_database_does_not_stop_startup()
    {
        using var api = Create(server.UnreachableConnectionString());

        Assert.Equal(HttpStatusCode.OK, (await api.GetAsync("/health/live")).Status);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await api.GetAsync("/health/ready")).Status);
    }

    /// <summary>Waits until the engine listens on a connection that is not one of <paramref name="old"/>.</summary>
    private static async Task<int> ListenerAsync(TestDatabase database, int[] old)
    {
        var listener = 0;
        await EventuallyAsync(
            async () =>
            {
                listener = (await database.ListenerProcessesAsync()).FirstOrDefault(pid => !old.Contains(pid));
                return listener != 0;
            },
            Reconnect,
            "The engine did not listen for changes.");
        return listener;
    }
}
