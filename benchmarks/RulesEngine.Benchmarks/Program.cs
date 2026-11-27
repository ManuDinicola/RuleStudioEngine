using BenchmarkDotNet.Running;
using RulesEngine.Benchmarks;

if (args is ["latency"])
{
    return await LatencySample.RunAsync(CancellationToken.None) ? 0 : 1;
}

BenchmarkSwitcher.FromAssembly(typeof(EvaluationBenchmarks).Assembly).Run(args.Length == 0 ? ["--filter", "*"] : args);
return 0;
