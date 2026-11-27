using RulesEngine.Domain;

namespace RulesEngine.Rules.Tests;

public sealed class MinimumAgeRuleTests
{
    private static readonly MinimumAgeParameters Eighteen = new() { MinimumAge = 18 };

    [Theory]
    [InlineData(18)]
    [InlineData(19)]
    public async Task Satisfied_at_or_above_the_minimum(int age)
    {
        var outcome = await new MinimumAgeRule().EvaluateAsync(
            Applications.With(age: age), Eighteen, TestContext.Current.CancellationToken);

        Assert.Equal(RuleOutcome.Satisfied(), outcome);
    }

    [Fact]
    public async Task Not_satisfied_below_the_minimum_with_a_reason()
    {
        var outcome = await new MinimumAgeRule().EvaluateAsync(
            Applications.With(age: 17), Eighteen, TestContext.Current.CancellationToken);

        Assert.Equal(RuleOutcome.NotSatisfied("Age 17 is below 18"), outcome);
    }
}
