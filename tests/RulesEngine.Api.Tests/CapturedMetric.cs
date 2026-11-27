namespace RulesEngine.Api.Tests;

internal sealed record CapturedMetric(
    string Meter, string Name, IReadOnlyList<string> Tags, IReadOnlyList<double> HistogramBounds);
