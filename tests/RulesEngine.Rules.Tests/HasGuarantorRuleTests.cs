using RulesEngine.Domain;

namespace RulesEngine.Rules.Tests;

public sealed class HasGuarantorRuleTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Satisfied_exactly_when_there_is_a_guarantor_without_a_reason(bool hasGuarantor)
    {
        var outcome = await new HasGuarantorRule().EvaluateAsync(
            Applications.With(hasGuarantor: hasGuarantor), new NoParameters(), TestContext.Current.CancellationToken);

        Assert.Equal(new RuleOutcome(hasGuarantor), outcome);
    }
}
