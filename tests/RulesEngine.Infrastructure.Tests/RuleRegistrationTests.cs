using Microsoft.Extensions.DependencyInjection;
using RulesEngine.Application.Ports.Driven;
using RulesEngine.Domain;
using RulesEngine.Infrastructure.Configuration;
using RulesEngine.Infrastructure.Tests.FakeRules;

namespace RulesEngine.Infrastructure.Tests;

public sealed class RuleRegistrationTests
{
    [Fact]
    public void A_registered_rule_is_described()
    {
        using var provider = new ServiceCollection().AddRules([typeof(RecordingRule)]).BuildServiceProvider();
        var registry = provider.GetRequiredService<IRuleRegistry>();

        Assert.True(registry.TryGet("fake.recording", out var rule));
        Assert.Equal("Records its calls", rule.Description);
        Assert.Equal(typeof(RecordingRule), rule.RuleType);
        Assert.Equal(typeof(FakeInput), rule.InputType);
        Assert.Equal(typeof(FakeParameters), rule.ParametersType);
        Assert.Equal("fake-input", rule.ContextSchemaId);
        Assert.Equal("fake.recording", rule.DisplayName);
        Assert.False(rule.Deprecated);
    }

    [Theory]
    [InlineData(typeof(NamedRule), "A friendly name", true)]
    [InlineData(typeof(BlankNameRule), "fake.blank-name", false)]
    public void The_display_name_and_deprecation_come_from_the_attribute(
        Type type, string displayName, bool deprecated)
    {
        using var provider = new ServiceCollection().AddRules([type]).BuildServiceProvider();

        var rule = Assert.Single(provider.GetRequiredService<IRuleRegistry>().Rules);

        Assert.Equal(displayName, rule.DisplayName);
        Assert.Equal(deprecated, rule.Deprecated);
    }

    [Theory]
    [InlineData("unknown")]
    [InlineData("FAKE.RECORDING")]
    public void An_unknown_id_is_not_found(string id)
    {
        using var provider = new ServiceCollection().AddRules([typeof(RecordingRule)]).BuildServiceProvider();

        Assert.False(provider.GetRequiredService<IRuleRegistry>().TryGet(id, out var rule));
        Assert.Null(rule);
    }

    [Fact]
    public async Task The_invoker_passes_everything_through_to_one_singleton_instance()
    {
        using var provider = new ServiceCollection().AddRules([typeof(RecordingRule)]).BuildServiceProvider();
        var registry = provider.GetRequiredService<IRuleRegistry>();
        Assert.True(registry.TryGet("fake.recording", out var rule));
        var input = new FakeInput { Value = 1 };
        var parameters = new FakeParameters { Threshold = 2 };
        using var source = new CancellationTokenSource();

        await rule.InvokeAsync(input, parameters, source.Token);
        var second = await rule.InvokeAsync(input, parameters, source.Token);

        Assert.Equal(RuleOutcome.Satisfied("call 2"), second);
        var instance = provider.GetRequiredService<RecordingRule>();
        Assert.Equal(2, instance.Calls.Count);
        Assert.All(instance.Calls, call =>
        {
            Assert.Same(input, call.Input);
            Assert.Same(parameters, call.Parameters);
            Assert.Equal(source.Token, call.Token);
        });
    }

    [Fact]
    public async Task A_rule_with_a_constructor_dependency_is_resolved_and_invoked()
    {
        using var provider = new ServiceCollection()
            .AddSingleton(TimeProvider.System)
            .AddRules([typeof(ClockRule)])
            .BuildServiceProvider();
        Assert.True(provider.GetRequiredService<IRuleRegistry>().TryGet("fake.clock", out var rule));

        var outcome = await rule.InvokeAsync(
            new FakeInput { Value = TimeProvider.System.GetUtcNow().Year },
            new NoParameters(),
            TestContext.Current.CancellationToken);

        Assert.True(outcome.IsSatisfied);
    }

    [Fact]
    public void A_missing_rule_dependency_fails_when_the_registry_is_resolved()
    {
        using var provider = new ServiceCollection().AddRules([typeof(ClockRule)]).BuildServiceProvider();

        Assert.Throws<InvalidOperationException>(() => provider.GetRequiredService<IRuleRegistry>());
    }
}
