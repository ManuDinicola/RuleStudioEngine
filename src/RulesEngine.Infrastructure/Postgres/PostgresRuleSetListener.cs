using System.Threading.Channels;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using RulesEngine.Infrastructure.Configuration;
using RulesEngine.Infrastructure.RuleSets;

namespace RulesEngine.Infrastructure.Postgres;

/// <summary>
/// Keeps the snapshot in line with the database. It loads at startup, on every notification on
/// <see cref="Channel"/>, after every reconnection (changes made meanwhile were not notified to this instance) and
/// every <see cref="RulesEngineOptions.PollSeconds"/> in case a notification was missed.
/// </summary>
/// <remarks>
/// Startup never waits for the database: the service is alive at once and ready after the first successful load
/// (SPEC 2 Q-S7). A failed load keeps the current snapshot; loading and listening retry with backoff.
/// </remarks>
internal sealed partial class PostgresRuleSetListener(
    PostgresConnections connections,
    PostgresRuleSetLoader loader,
    RuleSetStore store,
    RuleSetMetrics metrics,
    IOptions<RulesEngineOptions> options,
    ILogger<PostgresRuleSetListener> logger) : IHostedService, IDisposable
{
    /// <summary>The notification channel Studio notifies after a publish, retire or archive.</summary>
    public const string Channel = "rules_changed";

    private const string Listen = "LISTEN " + Channel;

    private static readonly TimeSpan FirstRetryDelay = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan MaxRetryDelay = TimeSpan.FromSeconds(30);

    // Holds at most one pending signal: any number of changes need only one more load.
    private readonly Channel<bool> _changes = System.Threading.Channels.Channel.CreateBounded<bool>(
        new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });

    private readonly CancellationTokenSource _stopping = new();
    private Task _running = Task.CompletedTask;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _running = Task.WhenAll(
            Task.Run(() => LoadOnChangeAsync(_stopping.Token), CancellationToken.None),
            Task.Run(() => ListenAsync(_stopping.Token), CancellationToken.None));
        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        await _stopping.CancelAsync().ConfigureAwait(false);
        await _running.WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    // _stopping is cancelled, never disposed. A host can be stopped by two callers at once (StopAsync also ends Run,
    // which then stops and disposes the host), so StopAsync may run during or after Dispose and must still work.
    // Without a timer or a wait handle, the source holds nothing that needs releasing.
    public void Dispose() => _stopping.Cancel();

    private static TimeSpan Longer(TimeSpan delay) => delay * 2 < MaxRetryDelay ? delay * 2 : MaxRetryDelay;

    private async Task LoadOnChangeAsync(CancellationToken ct)
    {
        var poll = TimeSpan.FromSeconds(options.Value.PollSeconds);
        var retry = FirstRetryDelay;
        var wait = TimeSpan.Zero;
        try
        {
            while (true)
            {
                await WaitForChangeAsync(wait, ct).ConfigureAwait(false);
                if (await TryLoadAsync(ct).ConfigureAwait(false))
                {
                    wait = poll;
                    retry = FirstRetryDelay;
                }
                else
                {
                    wait = retry < poll ? retry : poll;
                    retry = Longer(retry);
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // The host is stopping.
        }
    }

    /// <summary>Returns at a change signal or after the timeout, whichever comes first.</summary>
    private async Task WaitForChangeAsync(TimeSpan timeout, CancellationToken ct)
    {
        using var timer = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timer.CancelAfter(timeout);
        try
        {
            await _changes.Reader.WaitToReadAsync(timer.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            // Time for a poll or a retry.
        }

        // A change signalled from now on, even during the load, leads to one more load.
        _changes.Reader.TryRead(out _);
    }

    private async Task<bool> TryLoadAsync(CancellationToken ct)
    {
        try
        {
            var load = await loader.LoadAsync(ct).ConfigureAwait(false);
            store.Replace(load.Snapshot);

            foreach (var version in load.Invalid)
            {
                metrics.Invalid(version.Id, version.Version);
                foreach (var error in version.Errors)
                {
                    LogInvalid(logger, version.Id, version.Version, error.Location, error.Message);
                }
            }

            LogLoaded(logger, load.Snapshot.RuleSets.Count, load.Invalid.Count);
            return true;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            // One failed load must never end loading. Pooled connections may have been ended by the server, so the
            // next load opens new ones.
            metrics.ReloadFailed();
            connections.Queries.Clear();
            LogLoadFailed(logger, exception);
            return false;
        }
    }

    private async Task ListenAsync(CancellationToken ct)
    {
        var retry = FirstRetryDelay;
        while (true)
        {
            try
            {
                await ListenOnceAsync(() => retry = FirstRetryDelay, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                LogListenFailed(logger, retry.TotalSeconds, exception);
            }

            try
            {
                await Task.Delay(retry, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return;
            }

            retry = Longer(retry);
        }
    }

    /// <summary>Listens until the connection fails or the host stops.</summary>
    private async Task ListenOnceAsync(Action listening, CancellationToken ct)
    {
        var connection = await connections.Listening.OpenConnectionAsync(ct).ConfigureAwait(false);
        await using (connection.ConfigureAwait(false))
        {
            connection.Notification += (_, _) => _changes.Writer.TryWrite(true);
            await using (var command = new NpgsqlCommand(Listen, connection))
            {
                await command.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
            }

            listening();
            LogListening(logger, Channel);

            // Changes made while this instance was not listening were never notified to it.
            _changes.Writer.TryWrite(true);

            while (true)
            {
                await connection.WaitAsync(ct).ConfigureAwait(false);
            }
        }
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Loaded {Count} rule sets from PostgreSQL; {Unavailable} published versions are unavailable")]
    private static partial void LogLoaded(ILogger logger, int count, int unavailable);

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "Rule set {RuleSetId} version {Version} is unavailable. '{Location}': {Error}")]
    private static partial void LogInvalid(
        ILogger logger, string ruleSetId, int version, string location, string error);

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "Rule sets could not be loaded from PostgreSQL; the current ones stay active")]
    private static partial void LogLoadFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Listening for rule-set changes on channel {Channel}")]
    private static partial void LogListening(ILogger logger, string channel);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Listening for rule-set changes failed; reconnecting in {DelaySeconds} s")]
    private static partial void LogListenFailed(ILogger logger, double delaySeconds, Exception exception);
}
