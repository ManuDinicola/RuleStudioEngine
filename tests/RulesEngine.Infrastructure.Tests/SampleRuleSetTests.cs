using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using RulesEngine.Application.Contexts;
using RulesEngine.Application.Evaluation;
using RulesEngine.Application.Ports.Driven;
using RulesEngine.Domain;
using RulesEngine.Infrastructure.Configuration;
using RulesEngine.Infrastructure.Tests.FakeRules;
using RulesEngine.Rules;

namespace RulesEngine.Infrastructure.Tests;

public sealed class SampleRuleSetTests
{
    [Fact]
    public async Task Sample_rule_set_reproduces_the_spec_trace()
    {
        using var provider = new ServiceCollection()
            .AddRules(typeof(MinimumAgeRule).Assembly)
            .BuildServiceProvider();
        var registry = provider.GetRequiredService<IRuleRegistry>();
        var parameterBinder = provider.GetRequiredService<IParameterBinder>();

        RuleNode Rule(int order, string id, string? parameters = null)
        {
            Assert.True(registry.TryGet(id, out var descriptor));
            var bound = parameterBinder.Bind(
                descriptor, parameters is null ? null : JsonElement.Parse(parameters));
            Assert.Empty(bound.Errors);
            return new RuleNode(order, id, bound.Value!);
        }

        var root = new GroupNode(0, LogicalOperator.And,
        [
            Rule(10, "applicant.minimum-age", """{ "minimumAge": 18 }"""),
            new GroupNode(20, LogicalOperator.Or,
            [
                Rule(10, "applicant.country-in", """{ "countries": ["BE", "LU", "NL"] }"""),
                Rule(20, "loan.has-guarantor"),
            ]),
            new GroupNode(30, LogicalOperator.Not, [Rule(10, "applicant.is-blacklisted")]),
        ]);

        var context = provider.GetRequiredService<IContextBinder>().Bind(
            JsonElement.Parse(
                """
                {
                  "applicant": { "age": 34, "countryCode": "FR", "isBlacklisted": false },
                  "amount": 25000,
                  "hasGuarantor": true
                }
                """),
            [new InputRequirement(typeof(LoanApplication), [.. registry.Rules.Select(rule => rule.Id)])]);
        Assert.Empty(context.Errors);

        var result = await new ExpressionEvaluator().EvaluateAsync(
            root,
            EvaluationMode.ShortCircuit,
            new BoundRuleInvoker(registry, context.Inputs, default),
            TestContext.Current.CancellationToken);

        Assert.True(result.Decision);
        Assert.Equal(
            [
                new TraceEntry("/", "and", TraceResult.Satisfied),
                new TraceEntry("/10", "applicant.minimum-age", TraceResult.Satisfied),
                new TraceEntry("/20", "or", TraceResult.Satisfied),
                new TraceEntry("/20/10", "applicant.country-in", TraceResult.NotSatisfied, "FR is not in [BE, LU, NL]"),
                new TraceEntry("/20/20", "loan.has-guarantor", TraceResult.Satisfied),
                new TraceEntry("/30", "not", TraceResult.Satisfied),
                new TraceEntry("/30/10", "applicant.is-blacklisted", TraceResult.NotSatisfied),
            ],
            result.Trace);
    }

    [Fact]
    public async Task A_context_that_failed_to_bind_cannot_reach_a_rule()
    {
        using var provider = new ServiceCollection().AddRules([typeof(RecordingRule)]).BuildServiceProvider();
        var registry = provider.GetRequiredService<IRuleRegistry>();
        var context = provider.GetRequiredService<IContextBinder>().Bind(
            JsonElement.Parse("{ }"), [new InputRequirement(typeof(FakeInput), ["fake.recording"])]);
        Assert.NotEmpty(context.Errors);

        await Assert.ThrowsAsync<RuleFailedException>(async () => await new ExpressionEvaluator().EvaluateAsync(
            new RuleNode(0, "fake.recording", new FakeParameters { Threshold = 1 }),
            EvaluationMode.ShortCircuit,
            new BoundRuleInvoker(registry, context.Inputs, default),
            TestContext.Current.CancellationToken));

        Assert.Empty(provider.GetRequiredService<RecordingRule>().Calls);
    }
}
