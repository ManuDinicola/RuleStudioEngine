using Microsoft.Extensions.DependencyInjection;
using RulesEngine.Application;
using RulesEngine.Infrastructure;
using RulesEngine.Infrastructure.Tests.FakeRules;
using RulesEngine.Rules;

namespace RulesEngine.Infrastructure.Tests;

public sealed class RuleScannerTests
{
    [Theory]
    [InlineData(typeof(AttributeWithoutContract))]
    [InlineData(typeof(ContractWithoutAttribute))]
    [InlineData(typeof(BlankIdRule))]
    [InlineData(typeof(OpenGenericRule<>))]
    [InlineData(typeof(TwoContractsRule))]
    [InlineData(typeof(AbstractAttributedRule))]
    public void An_invalid_rule_class_is_rejected_by_name(Type type)
    {
        var thrown = Assert.Throws<RuleRegistrationException>(() => new ServiceCollection().AddRules([type]));

        Assert.Contains(type.Name, Assert.Single(thrown.Errors), StringComparison.Ordinal);
    }

    [Fact]
    public void A_duplicate_id_is_rejected_naming_both_classes()
    {
        var thrown = Assert.Throws<RuleRegistrationException>(
            () => new ServiceCollection().AddRules([typeof(RecordingRule), typeof(DuplicateIdRule)]));

        var error = Assert.Single(thrown.Errors);
        Assert.Contains("fake.recording", error, StringComparison.Ordinal);
        Assert.Contains(nameof(RecordingRule), error, StringComparison.Ordinal);
        Assert.Contains(nameof(DuplicateIdRule), error, StringComparison.Ordinal);
    }

    [Fact]
    public void All_scan_errors_are_reported_together()
    {
        var thrown = Assert.Throws<RuleRegistrationException>(() => new ServiceCollection().AddRules(
            [typeof(AttributeWithoutContract), typeof(ContractWithoutAttribute), typeof(BlankIdRule)]));

        Assert.Equal(3, thrown.Errors.Count);
        Assert.All(thrown.Errors, error => Assert.Contains(error, thrown.Message, StringComparison.Ordinal));
    }

    [Fact]
    public void Non_rules_and_abstract_bases_without_the_attribute_are_ignored()
    {
        using var provider = new ServiceCollection()
            .AddRules([typeof(FakeInput), typeof(AbstractBaseWithoutAttribute), typeof(RecordingRule), typeof(IDisposable)])
            .BuildServiceProvider();

        var rule = Assert.Single(provider.GetRequiredService<IRuleRegistry>().Rules);

        Assert.Equal("fake.recording", rule.Id);
    }

    [Fact]
    public void The_rules_assembly_yields_the_four_sample_rules_sorted_by_id()
    {
        using var provider = new ServiceCollection()
            .AddRules(typeof(MinimumAgeRule).Assembly)
            .BuildServiceProvider();

        var rules = provider.GetRequiredService<IRuleRegistry>().Rules;

        Assert.Equal(
            ["applicant.country-in", "applicant.is-blacklisted", "applicant.minimum-age", "loan.has-guarantor"],
            rules.Select(rule => rule.Id));
        Assert.All(rules, rule => Assert.Equal(typeof(LoanApplication), rule.InputType));
    }
}
