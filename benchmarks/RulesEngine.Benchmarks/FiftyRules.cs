using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RulesEngine.Application.Evaluation;
using RulesEngine.Application.Validation;
using RulesEngine.Domain;
using RulesEngine.Infrastructure.Configuration;
using RulesEngine.Rules;

namespace RulesEngine.Benchmarks;

/// <summary>
/// The measured case: 50 rule nodes in 'full' mode, so that every rule runs, through the same use case as the API.
/// Parsing the HTTP request is not included.
/// </summary>
internal sealed class FiftyRules : IDisposable
{
    public const int RuleCount = 50;

    private const int RulesPerGroup = 5;

    private static readonly ExpressionLimits Limits = new(10, 200);

    private static readonly string[] Rules =
    [
        """ "rule": "applicant.minimum-age", "parameters": { "minimumAge": 18 } """,
        """ "rule": "applicant.country-in", "parameters": { "countries": ["BE", "LU", "NL"] } """,
        """ "rule": "loan.has-guarantor" """,
        """ "rule": "applicant.is-blacklisted" """,
    ];

    private readonly DirectoryInfo _folder;
    private readonly IHost _host;
    private readonly EvaluateDecision _useCase;
    private readonly EvaluationRequest _loaded;
    private readonly EvaluationRequest _inline;

    private FiftyRules(DirectoryInfo folder, IHost host, JsonElement expression)
    {
        _folder = folder;
        _host = host;
        _useCase = host.Services.GetRequiredService<EvaluateDecision>();

        var context = JsonElement.Parse(
            """
            { "applicant": { "age": 34, "countryCode": "FR", "isBlacklisted": false },
              "amount": 25000, "hasGuarantor": true }
            """);
        _loaded = new EvaluationRequest("fifty", null, null, context, EvaluationMode.Full);
        _inline = new EvaluationRequest(null, null, expression, context, EvaluationMode.Full)
        {
            ContextSchema = "loan-application",
        };
    }

    /// <summary>Loads the rule set and fails unless both cases really run all 50 rules.</summary>
    public static async Task<FiftyRules> CreateAsync(CancellationToken ct)
    {
        var expression = Expression(RuleCount);
        var folder = Directory.CreateTempSubdirectory("benchmark-rules-");
        await File.WriteAllTextAsync(
            Path.Combine(folder.FullName, "fifty.json"),
            $$"""
            { "id": "fifty", "version": 1, "contextSchema": "loan-application", "expression": {{expression}} }
            """,
            ct);

        var builder = Host.CreateEmptyApplicationBuilder(null);
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?> { ["RulesEngine:RuleSetsPath"] = folder.FullName });
        builder.Services.AddLogging();
        builder.Services.AddRules(typeof(MinimumAgeRule).Assembly);
        builder.Services.AddRuleSets(builder.Configuration);
        var host = builder.Build();
        await host.StartAsync(ct);

        var benchmark = new FiftyRules(folder, host, JsonElement.Parse(expression));
        await benchmark.VerifyAsync(benchmark._loaded, ct);
        await benchmark.VerifyAsync(benchmark._inline, ct);
        return benchmark;
    }

    /// <summary>A loaded rule set: context binding and evaluation.</summary>
    public ValueTask<EvaluationOutcome> EvaluateLoadedAsync(CancellationToken ct) =>
        _useCase.ExecuteAsync(_loaded, Limits, ct);

    /// <summary>An inline expression: also reading, validation and parameter binding.</summary>
    public ValueTask<EvaluationOutcome> EvaluateInlineAsync(CancellationToken ct) =>
        _useCase.ExecuteAsync(_inline, Limits, ct);

    public void Dispose()
    {
        _host.Dispose();
        _folder.Delete(recursive: true);
    }

    /// <summary>An 'and' of 'or' groups with five rules each.</summary>
    private static string Expression(int ruleCount)
    {
        var groups = Enumerable.Range(0, ruleCount)
            .Chunk(RulesPerGroup)
            .Select((chunk, group) =>
            {
                var leaves = chunk.Select((rule, order) =>
                    $$"""{ "kind": "rule", "order": {{order}}, {{Rules[rule % Rules.Length]}} }""");
                return $$"""{ "kind": "or", "order": {{group}}, "children": [ {{string.Join(',', leaves)}} ] }""";
            });

        return $$"""{ "kind": "and", "children": [ {{string.Join(',', groups)}} ] }""";
    }

    private async Task VerifyAsync(EvaluationRequest request, CancellationToken ct)
    {
        var outcome = await _useCase.ExecuteAsync(request, Limits, ct);

        var ran = outcome is DecisionMade decision
            ? decision.Trace.Count(entry =>
                entry.Result != TraceResult.Skipped && entry.Node is not ("and" or "or" or "xor" or "not"))
            : 0;
        if (ran != RuleCount)
        {
            throw new InvalidOperationException(
                $"The benchmark must run {RuleCount} rules but ran {ran} ({outcome.GetType().Name}).");
        }
    }
}
