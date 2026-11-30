namespace RulesEngine.Infrastructure.Configuration;

/// <summary>Where the engine reads its rule sets from.</summary>
public enum RuleSetSource
{
    /// <summary>The JSON files of the rule-set folder (SPEC 1).</summary>
    Files,

    /// <summary>The published versions in PostgreSQL, written by Rule Studio.</summary>
    Postgres,
}
