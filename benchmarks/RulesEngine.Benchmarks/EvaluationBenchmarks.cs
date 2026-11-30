using BenchmarkDotNet.Attributes;
using RulesEngine.Application.Evaluation;

namespace RulesEngine.Benchmarks;

/// <summary>
/// Mean time and allocations. Percentiles here would describe averages over batches of calls; the p95 of single
/// evaluations comes from <see cref="LatencySample"/>. Not sealed because BenchmarkDotNet derives from it.
/// </summary>
[MemoryDiagnoser]
[InProcess]
public class EvaluationBenchmarks
{
    private FiftyRules _rules = null!;

    [GlobalSetup]
    public void Setup() => _rules = FiftyRules.CreateAsync(CancellationToken.None).GetAwaiter().GetResult();

    [GlobalCleanup]
    public void Cleanup() => _rules.Dispose();

    [Benchmark]
    public ValueTask<EvaluationOutcome> LoadedRuleSet() => _rules.EvaluateLoadedAsync(CancellationToken.None);

    [Benchmark]
    public ValueTask<EvaluationOutcome> InlineExpression() => _rules.EvaluateInlineAsync(CancellationToken.None);
}
