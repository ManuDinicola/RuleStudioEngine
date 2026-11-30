using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RulesEngine.Infrastructure.RuleSets;

namespace RulesEngine.Infrastructure.Files;

/// <summary>Loads the rule sets before the service accepts requests, and stops startup when any is invalid.</summary>
internal sealed partial class RuleSetStartupService(
    IRuleSetLoader loader, RuleSetStore store, ILogger<RuleSetStartupService> logger) : IHostedLifecycleService
{
    public Task StartingAsync(CancellationToken cancellationToken)
    {
        var load = loader.Load();
        if (load.Snapshot is not { } snapshot)
        {
            foreach (var error in load.Errors)
            {
                LogFileError(logger, error.File, error.Location, error.Message);
            }

            throw new RuleSetLoadException(load.Errors);
        }

        store.Replace(snapshot);
        LogLoaded(logger, snapshot.RuleSets.Count);
        return Task.CompletedTask;
    }

    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StartedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StoppingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StoppedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    [LoggerMessage(Level = LogLevel.Critical, Message = "Invalid rule set {File} at '{Location}': {Error}")]
    private static partial void LogFileError(ILogger logger, string file, string location, string error);

    [LoggerMessage(Level = LogLevel.Information, Message = "Loaded {Count} rule sets")]
    private static partial void LogLoaded(ILogger logger, int count);
}
