using System.Diagnostics.Metrics;
using RuleStudio.Application.Validation;

namespace RuleStudio.Application.Publishing;

/// <summary>The metrics of publishing (SPEC 2 section 13).</summary>
public sealed class PublishMetrics
{
    private readonly Counter<long> _publishes;
    private readonly Counter<long> _rejections;

    /// <summary>Creates the instruments. The factory owns the meter.</summary>
    public PublishMetrics(IMeterFactory meterFactory)
    {
        ArgumentNullException.ThrowIfNull(meterFactory);
        var meter = meterFactory.Create(ValidationMetrics.MeterName);
        _publishes = meter.CreateCounter<long>("studio.publishes");
        _rejections = meter.CreateCounter<long>("studio.publish.rejections");
    }

    /// <summary>Counts a version that was published.</summary>
    public void Published() => _publishes.Add(1);

    /// <summary>Counts a publish that was refused.</summary>
    /// <param name="reason">A problem type: one of a small, fixed set.</param>
    public void Rejected(string reason) => _rejections.Add(1, new KeyValuePair<string, object?>("reason", reason));
}
