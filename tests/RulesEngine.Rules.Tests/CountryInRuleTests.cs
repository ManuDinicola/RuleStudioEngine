using RulesEngine.Domain;

namespace RulesEngine.Rules.Tests;

public sealed class CountryInRuleTests
{
    private static readonly CountryInParameters Benelux = new() { Countries = ["BE", "LU", "NL"] };

    [Theory]
    [InlineData("BE")]
    [InlineData("be")]
    [InlineData("NL")]
    public async Task Satisfied_when_the_country_is_listed_ignoring_case(string code)
    {
        var outcome = await Evaluate(code, Benelux);

        Assert.Equal(RuleOutcome.Satisfied(), outcome);
    }

    [Fact]
    public async Task Not_satisfied_when_the_country_is_not_listed()
    {
        var outcome = await Evaluate("FR", Benelux);

        Assert.Equal(RuleOutcome.NotSatisfied("FR is not in [BE, LU, NL]"), outcome);
    }

    [Fact]
    public async Task An_empty_code_is_not_satisfied()
    {
        var outcome = await Evaluate("", Benelux);

        Assert.False(outcome.IsSatisfied);
    }

    [Theory]
    [InlineData("BE", true)]
    [InlineData("LU", false)]
    public async Task A_single_entry_list_works(string code, bool expected)
    {
        var outcome = await Evaluate(code, new CountryInParameters { Countries = ["BE"] });

        Assert.Equal(expected, outcome.IsSatisfied);
    }

    private static ValueTask<RuleOutcome> Evaluate(string code, CountryInParameters parameters) =>
        new CountryInRule().EvaluateAsync(
            Applications.With(countryCode: code), parameters, TestContext.Current.CancellationToken);
}
