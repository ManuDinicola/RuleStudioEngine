namespace RuleStudio.Application.Publishing;

internal static class StoredTime
{
    // PostgreSQL keeps microseconds: without the rest, a time reads back as it was answered.
    public static DateTimeOffset StoredNow(this TimeProvider time)
    {
        var now = time.GetUtcNow();
        return now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMicrosecond));
    }
}
