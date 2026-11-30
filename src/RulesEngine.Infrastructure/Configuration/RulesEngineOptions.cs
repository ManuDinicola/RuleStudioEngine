using System.ComponentModel.DataAnnotations;

namespace RulesEngine.Infrastructure.Configuration;

/// <summary>Where rule sets come from, read once at startup.</summary>
public sealed record RulesEngineOptions
{
    /// <summary>Configuration section that holds the settings.</summary>
    public const string SectionName = "RulesEngine";

    /// <summary>Where rule sets are read from.</summary>
    public RuleSetSource RuleSetSource { get; set; } = RuleSetSource.Files;

    /// <summary>
    /// With the PostgreSQL source, how often all rule sets are reloaded in case a notification was missed.
    /// </summary>
    [Range(1, 86400)]
    public int PollSeconds { get; set; } = 60;

    /// <summary>Folder of rule-set files; a relative path starts at the content root.</summary>
    [Required]
    public string RuleSetsPath { get; set; } = "rulesets";
}
