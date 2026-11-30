using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Globalization;

namespace RulesEngine.Infrastructure.RuleSets;

/// <summary>Metrics of rule-set loading.</summary>
internal sealed class RuleSetMetrics
{
    private readonly Counter<long> _reloadFailures;
    private readonly Counter<long> _invalid;

    // The factory owns the meter and disposes it with the container.
    public RuleSetMetrics(IMeterFactory meterFactory)
    {
        var meter = meterFactory.Create("RulesEngine");
        _reloadFailures = meter.CreateCounter<long>("rules.ruleset.reload.failures");
        _invalid = meter.CreateCounter<long>("rules.ruleset.invalid");
    }

    public void ReloadFailed() => _reloadFailures.Add(1);

    /// <summary>A load found a published version that failed validation.</summary>
    public void Invalid(string ruleSet, int version) =>
        _invalid.Add(1, new TagList
        {
            { "ruleset", ruleSet },
            { "version", version.ToString(CultureInfo.InvariantCulture) },
        });
}
