using System.Reflection;
using RulesEngine.Domain;

namespace RulesEngine.ArchitectureTests;

public sealed class RuleShapeTests
{
    [Fact]
    public void Every_rule_is_sealed_and_has_the_rule_attribute()
    {
        var rules = Assembly.Load("RulesEngine.Rules")
            .GetTypes()
            .Where(type => type.IsClass && type.GetInterfaces().Any(IsRuleContract))
            .ToList();

        // Guards against the test passing because it found nothing. New rules need no change here.
        Assert.Subset(
            rules.Select(rule => rule.Name).ToHashSet(StringComparer.Ordinal),
            new HashSet<string>(StringComparer.Ordinal)
            {
                "MinimumAgeRule", "CountryInRule", "HasGuarantorRule", "IsBlacklistedRule",
            });
        Assert.All(rules, rule =>
        {
            Assert.True(rule.IsSealed, $"{rule.Name} is not sealed.");
            Assert.NotNull(rule.GetCustomAttribute<RuleAttribute>());
        });
    }

    private static bool IsRuleContract(Type type) =>
        type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IRule<,>);
}
