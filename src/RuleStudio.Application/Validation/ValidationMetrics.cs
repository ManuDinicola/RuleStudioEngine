using System.Diagnostics.Metrics;

namespace RuleStudio.Application.Validation;

/// <summary>The metric of graph validation (SPEC 2 section 13).</summary>
public sealed class ValidationMetrics
{
    /// <summary>The meter of every Studio metric.</summary>
    public const string MeterName = "RuleStudio";

    private readonly Histogram<double> _duration;

    /// <summary>Creates the instrument. The factory owns the meter.</summary>
    public ValidationMetrics(IMeterFactory meterFactory)
    {
        ArgumentNullException.ThrowIfNull(meterFactory);
        _duration = meterFactory.Create(MeterName).CreateHistogram<double>("studio.validation.duration", unit: "ms");
    }

    /// <summary>Records how long one validation took.</summary>
    public void Validated(TimeSpan duration) => _duration.Record(duration.TotalMilliseconds);
}
