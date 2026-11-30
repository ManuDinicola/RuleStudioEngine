namespace RulesEngine.Infrastructure.Files;

/// <summary>How changes are detected. Not configuration: only tests change these.</summary>
internal sealed record RuleSetWatcherSettings
{
    /// <summary>Whether to react to the file provider's change tokens.</summary>
    public bool UseFileNotifications { get; init; } = true;

    /// <summary>How often the backup check looks at the rule-set files.</summary>
    public TimeSpan BackupCheckInterval { get; init; } = TimeSpan.FromSeconds(2);
}
