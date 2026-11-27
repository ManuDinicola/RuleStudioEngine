using System.Globalization;
using RulesEngine.Domain;

namespace RulesEngine.Rules;

[Rule("applicant.minimum-age", "Applicant is at least the configured age",
    DisplayName = "Minimum age")]
public sealed class MinimumAgeRule : IRule<LoanApplication, MinimumAgeParameters>
{
    public ValueTask<RuleOutcome> EvaluateAsync(
        LoanApplication input, MinimumAgeParameters parameters, CancellationToken ct) =>
        ValueTask.FromResult(input.Applicant.Age >= parameters.MinimumAge
            ? RuleOutcome.Satisfied()
            : RuleOutcome.NotSatisfied(string.Create(
                CultureInfo.InvariantCulture,
                $"Age {input.Applicant.Age} is below {parameters.MinimumAge}")));
}
