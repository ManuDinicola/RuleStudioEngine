using RulesEngine.Domain;

namespace RulesEngine.Rules.Tests;

public sealed class IsBlacklistedRuleTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Satisfied_exactly_when_the_applicant_is_blacklisted_without_a_reason(bool isBlacklisted)
    {
        var outcome = await new IsBlacklistedRule().EvaluateAsync(
            Applications.With(isBlacklisted: isBlacklisted), new NoParameters(), TestContext.Current.CancellationToken);

        Assert.Equal(new RuleOutcome(isBlacklisted), outcome);
    }
}
