using System.Threading.Channels;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Primitives;

namespace RulesEngine.Infrastructure;

/// <summary>
/// Reloads the rule sets when files change. An invalid folder leaves the current snapshot in place. Must be
/// registered before <see cref="RuleSetStartupService"/>.
/// </summary>
internal sealed partial class RuleSetWatcher(
    RuleSetLocation location,
    IRuleSetLoader loader,
    RuleSetStore store,
    RuleSetMetrics metrics,
    ILogger<RuleSetWatcher> logger) : IHostedLifecycleService, IDisposable
{
    private static readonly TimeSpan Debounce = TimeSpan.FromMilliseconds(500);

    // Holds at most one pending signal: any number of changes need only one more reload.
    private readonly Channel<bool> _changes = Channel.CreateBounded<bool>(
        new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });

    private readonly CancellationTokenSource _stopping = new();
    private PhysicalFileProvider? _files;
    private IDisposable? _registration;
    private Task _reloading = Task.CompletedTask;

    // Watching starts before the first load, so that a change made during that load is not missed.
    public Task StartingAsync(CancellationToken cancellationToken)
    {
        var folder = location.Folder;
        if (Directory.Exists(folder))
        {
            var files = new PhysicalFileProvider(folder);
            _files = files;

            // OnChange asks for the next token before it runs the callback.
            _registration = ChangeToken.OnChange(
                () => files.Watch("*.json"), () => _changes.Writer.TryWrite(true));
        }

        return Task.CompletedTask;
    }

    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    // Reloading starts only after the first load, so the two never run at the same time.
    public Task StartedAsync(CancellationToken cancellationToken)
    {
        _reloading = Task.Run(() => ReloadOnChangeAsync(_stopping.Token), CancellationToken.None);
        return Task.CompletedTask;
    }

    public Task StoppingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        _registration?.Dispose();
        await _stopping.CancelAsync().ConfigureAwait(false);
        await _reloading.WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    public Task StoppedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public void Dispose()
    {
        _registration?.Dispose();
        _files?.Dispose();
        _stopping.Dispose();
    }

    private async Task ReloadOnChangeAsync(CancellationToken ct)
    {
        try
        {
            while (await _changes.Reader.WaitToReadAsync(ct).ConfigureAwait(false))
            {
                // Wait until the folder has been quiet for the whole delay.
                while (_changes.Reader.TryRead(out _))
                {
                    await Task.Delay(Debounce, ct).ConfigureAwait(false);
                }

                Reload();
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // The host is stopping.
        }
    }

    private void Reload()
    {
        try
        {
            var load = loader.Load();
            if (load.Snapshot is { } snapshot)
            {
                store.Replace(snapshot);
                LogReloaded(logger, snapshot.RuleSets.Count);
                return;
            }

            metrics.ReloadFailed();
            foreach (var error in load.Errors)
            {
                LogFileError(logger, error.File, error.Location, error.Message);
            }
        }
        catch (Exception exception)
        {
            // One failed reload must never end reloading.
            metrics.ReloadFailed();
            LogUnexpected(logger, exception);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Reloaded {Count} rule sets")]
    private static partial void LogReloaded(ILogger logger, int count);

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "Rule sets not reloaded; the previous ones stay active. {File} at '{Location}': {Error}")]
    private static partial void LogFileError(ILogger logger, string file, string location, string error);

    [LoggerMessage(Level = LogLevel.Error, Message = "Rule sets not reloaded; the previous ones stay active")]
    private static partial void LogUnexpected(ILogger logger, Exception exception);
}
