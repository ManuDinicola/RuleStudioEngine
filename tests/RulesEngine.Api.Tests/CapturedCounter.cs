using System.Diagnostics.Metrics;
using Microsoft.Extensions.DependencyInjection;

namespace RulesEngine.Api.Tests;

/// <summary>Records every count of one counter of one service, from now on: one entry of tags per count.</summary>
internal sealed class CapturedCounter : IDisposable
{
    private readonly MeterListener _listener = new();
    private readonly List<IReadOnlyDictionary<string, object?>> _counts = [];

    public CapturedCounter(IServiceProvider services, string name)
    {
        var meterFactory = services.GetRequiredService<IMeterFactory>();
        _listener.InstrumentPublished = (instrument, listener) =>
        {
            // Only this service's meter: other tests run their own at the same time.
            if (ReferenceEquals(instrument.Meter.Scope, meterFactory) && instrument.Name == name)
            {
                listener.EnableMeasurementEvents(instrument);
            }
        };
        _listener.SetMeasurementEventCallback<long>((_, value, tags, _) =>
        {
            var copy = tags.ToArray().ToDictionary(tag => tag.Key, tag => tag.Value);
            lock (_counts)
            {
                for (var i = 0; i < value; i++)
                {
                    _counts.Add(copy);
                }
            }
        });
        _listener.Start();
    }

    public IReadOnlyList<IReadOnlyDictionary<string, object?>> Counts
    {
        get
        {
            lock (_counts)
            {
                return [.. _counts];
            }
        }
    }

    public void Dispose() => _listener.Dispose();
}
