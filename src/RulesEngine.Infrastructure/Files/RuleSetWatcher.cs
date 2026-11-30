using System.Threading.Channels;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Primitives;
using RulesEngine.Infrastructure.RuleSets;

namespace RulesEngine.Infrastructure.Files;

/// <summary>
/// Reloads the rule sets when files change. An invalid folder leaves the current snapshot in place. Must be
/// registered before <see cref="RuleSetStartupService"/>.
/// </summary>
/// <remarks>
/// File notifications give a fast reaction. A periodic backup check covers what they miss or report late: a folder
/// that was deleted and recreated, links swapped underneath the files (Kubernetes ConfigMaps) and slow polling.
/// </remarks>
internal sealed partial class RuleSetWatcher(
    RuleSetLocation location,
    IRuleSetLoader loader,
    RuleSetStore store,
    RuleSetMetrics metrics,
    RuleSetWatcherSettings settings,
    ILogger<RuleSetWatcher> logger) : IHostedLifecycleService, IDisposable
{
    private static readonly TimeSpan Debounce = TimeSpan.FromMilliseconds(500);

    // Holds at most one pending signal: any number of changes need only one more reload.
    private readonly Channel<bool> _changes = Channel.CreateBounded<bool>(
        new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });

    private readonly CancellationTokenSource _stopping = new();
    private PhysicalFileProvider? _files;
    private IDisposable? _registration;
    private Task _watching = Task.CompletedTask;

    // The files as they were when last loaded, so that one change is never loaded twice.
    private volatile string _loadedFingerprint = "";
    private bool _retryUnchanged;

    // Watching starts before the first load, so that a change made during that load is not missed.
    public Task StartingAsync(CancellationToken cancellationToken)
    {
        var folder = location.Folder;
        _loadedFingerprint = RuleSetFiles.Fingerprint(folder);

        if (settings.UseFileNotifications && Directory.Exists(folder))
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
        var folder = location.Folder;
        _watching = Task.WhenAll(
            Task.Run(() => ReloadOnChangeAsync(folder, _stopping.Token), CancellationToken.None),
            Task.Run(() => CheckPeriodicallyAsync(folder, _stopping.Token), CancellationToken.None));
        return Task.CompletedTask;
    }

    public Task StoppingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        _registration?.Dispose();
        await _stopping.CancelAsync().ConfigureAwait(false);
        await _watching.WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    public Task StoppedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public void Dispose()
    {
        _registration?.Dispose();
        _files?.Dispose();

        // _stopping is deliberately not disposed. A host can be stopped by two callers at once (StopAsync also ends
        // Run, which then stops and disposes the host), so StopAsync may run during or after Dispose and must still
        // work. Without a timer or a wait handle, the source holds nothing that needs releasing.
    }

    private async Task CheckPeriodicallyAsync(string folder, CancellationToken ct)
    {
        try
        {
            using var timer = new PeriodicTimer(settings.BackupCheckInterval);
            while (await timer.WaitForNextTickAsync(ct).ConfigureAwait(false))
            {
                try
                {
                    if (RuleSetFiles.Fingerprint(folder) != _loadedFingerprint)
                    {
                        _changes.Writer.TryWrite(true);
                    }
                }
                catch (Exception exception)
                {
                    // One failed check must never end checking.
                    LogCheckFailed(logger, exception);
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // The host is stopping.
        }
    }

    private async Task ReloadOnChangeAsync(string folder, CancellationToken ct)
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

                Reload(folder);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // The host is stopping.
        }
    }

    private void Reload(string folder)
    {
        try
        {
            // Taken before loading: a change made during the load then shows up as a difference.
            var fingerprint = RuleSetFiles.Fingerprint(folder);
            if (fingerprint == _loadedFingerprint && !_retryUnchanged)
            {
                // A late notification for files that are already loaded.
                return;
            }

            _loadedFingerprint = fingerprint;
            var load = loader.Load();

            // A file that could not be read may be readable at the next notification without having changed.
            _retryUnchanged = load.CouldNotRead;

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
            _retryUnchanged = true;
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

    [LoggerMessage(Level = LogLevel.Error, Message = "Checking the rule-set folder for changes failed")]
    private static partial void LogCheckFailed(ILogger logger, Exception exception);
}
