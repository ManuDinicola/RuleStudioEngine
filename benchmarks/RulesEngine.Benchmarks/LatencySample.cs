using System.Diagnostics;
using System.Globalization;
using System.Runtime;
using System.Runtime.InteropServices;
using RulesEngine.Application.Evaluation;

namespace RulesEngine.Benchmarks;

/// <summary>Times single evaluations, one after another, and compares their p95 with the target.</summary>
internal static class LatencySample
{
    private const int Warmup = 20_000;
    private const int Samples = 100_000;
    private const double TargetMs = 5;

    public static async Task<bool> RunAsync(CancellationToken ct)
    {
        using var rules = await FiftyRules.CreateAsync(ct);

        Console.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"{RuntimeInformation.FrameworkDescription} on {RuntimeInformation.OSDescription}, "
            + $"{Environment.ProcessorCount} logical processors, server GC: {GCSettings.IsServerGC}"));
        Console.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"{FiftyRules.RuleCount} rules, 'full' mode, {Samples} single evaluations after {Warmup} warm-up"));

        var loaded = await MeasureAsync("loaded rule set  ", () => rules.EvaluateLoadedAsync(ct));
        var inline = await MeasureAsync("inline expression", () => rules.EvaluateInlineAsync(ct));
        return loaded && inline;
    }

    private static async Task<bool> MeasureAsync(string name, Func<ValueTask<EvaluationOutcome>> evaluate)
    {
        for (var i = 0; i < Warmup; i++)
        {
            await evaluate();
        }

        var milliseconds = new double[Samples];
        for (var i = 0; i < Samples; i++)
        {
            var started = Stopwatch.GetTimestamp();
            await evaluate();
            milliseconds[i] = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        }

        Array.Sort(milliseconds);
        var p95 = Percentile(milliseconds, 0.95);
        var passed = p95 < TargetMs;

        Console.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"{name}: p50 {Percentile(milliseconds, 0.50):F4} ms, p95 {p95:F4} ms, "
            + $"p99 {Percentile(milliseconds, 0.99):F4} ms, max {milliseconds[^1]:F2} ms -> "
            + $"{(passed ? "PASS" : "FAIL")} (p95 target < {TargetMs} ms)"));
        return passed;
    }

    // Nearest rank: the smallest sample that at least this share of the samples does not exceed.
    private static double Percentile(double[] sorted, double share) =>
        sorted[(int)Math.Ceiling(share * sorted.Length) - 1];
}
