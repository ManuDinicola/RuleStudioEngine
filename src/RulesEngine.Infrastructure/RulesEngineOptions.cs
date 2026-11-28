using System.ComponentModel.DataAnnotations;

namespace RulesEngine.Infrastructure;

/// <summary>Service settings, read once at startup.</summary>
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

    /// <summary>Whether callers may send their own expression.</summary>
    public bool AllowInlineExpressions { get; set; } = true;

    /// <summary>Deepest allowed expression; the root is depth 1. Capped so that recursion stays safe.</summary>
    [Range(1, 100)]
    public int MaxDepth { get; set; } = 10;

    /// <summary>Largest allowed number of nodes in one expression.</summary>
    [Range(1, int.MaxValue)]
    public int MaxNodes { get; set; } = 200;

    /// <summary>Largest accepted request body.</summary>
    [Range(1, int.MaxValue)]
    public int MaxRequestBodyBytes { get; set; } = 262144;
}
