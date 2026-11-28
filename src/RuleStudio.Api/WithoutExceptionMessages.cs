using System.Diagnostics;
using OpenTelemetry;

namespace RuleStudio.Api;

/// <summary>
/// Keeps from export every database span that recorded an exception. Npgsql records one for a failed command, message
/// included, and PostgreSQL's messages can quote row values, test contexts among them. An event cannot be taken off a
/// span, so the whole span goes: the request's own span still shows the failure. Must precede the exporter.
/// </summary>
internal sealed class WithoutExceptionMessages : BaseProcessor<Activity>
{
    public override void OnEnd(Activity data)
    {
        ArgumentNullException.ThrowIfNull(data);
        if (data.Source.Name != "Npgsql")
        {
            return;
        }

        foreach (ref readonly var item in data.EnumerateEvents())
        {
            if (item.Name == "exception")
            {
                data.ActivityTraceFlags &= ~ActivityTraceFlags.Recorded;
                return;
            }
        }
    }
}
