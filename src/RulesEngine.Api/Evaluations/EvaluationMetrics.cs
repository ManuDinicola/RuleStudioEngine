using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace RulesEngine.Api.Evaluations;

/// <summary>The metrics of evaluations. Tags come from configuration and results, never from the context.</summary>
internal sealed class EvaluationMetrics
{
    /// <summary>The meter of every metric of the service.</summary>
    public const string MeterName = "RulesEngine";

    public const string DurationName = "rules.evaluation.duration";

    private readonly Counter<long> _evaluations;
    private readonly Histogram<double> _duration;
    private readonly Counter<long> _errors;

    // The factory owns the meter and disposes it with the container.
    public EvaluationMetrics(IMeterFactory meterFactory)
    {
        var meter = meterFactory.Create(MeterName);
        _evaluations = meter.CreateCounter<long>("rules.evaluations");
        _duration = meter.CreateHistogram<double>(DurationName, unit: "ms");
        _errors = meter.CreateCounter<long>("rules.errors");
    }

    public void Decided(string ruleSet, string version, bool decision, double durationMs)
    {
        _evaluations.Add(1, new TagList
        {
            { "ruleset", ruleSet },
            { "version", version },
            { "decision", decision },
        });
        _duration.Record(durationMs, new KeyValuePair<string, object?>("ruleset", ruleSet));
    }

    public void RuleFailed(string ruleId) => _errors.Add(1, new KeyValuePair<string, object?>("rule", ruleId));
}
