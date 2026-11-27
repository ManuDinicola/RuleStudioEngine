using System.Diagnostics.Metrics;

namespace RulesEngine.Api;

/// <summary>Counts rules that threw.</summary>
internal sealed class RuleErrorMetrics
{
    private readonly Counter<long> _errors;

    // The factory owns the meter and disposes it with the container.
    public RuleErrorMetrics(IMeterFactory meterFactory) =>
        _errors = meterFactory.Create("RulesEngine").CreateCounter<long>("rules.errors");

    public void RuleFailed(string ruleId) => _errors.Add(1, new KeyValuePair<string, object?>("rule", ruleId));
}
