using System.Diagnostics.Metrics;

namespace RulesEngine.Infrastructure;

/// <summary>Metrics of rule-set loading.</summary>
internal sealed class RuleSetMetrics
{
    private readonly Counter<long> _reloadFailures;

    // The factory owns the meter and disposes it with the container.
    public RuleSetMetrics(IMeterFactory meterFactory) =>
        _reloadFailures = meterFactory.Create("RulesEngine").CreateCounter<long>("rules.ruleset.reload.failures");

    public void ReloadFailed() => _reloadFailures.Add(1);
}
