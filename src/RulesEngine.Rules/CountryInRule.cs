using RulesEngine.Domain;

namespace RulesEngine.Rules;

[Rule("applicant.country-in", "Applicant lives in one of the configured countries",
    DisplayName = "Country in list")]
public sealed class CountryInRule : IRule<LoanApplication, CountryInParameters>
{
    public ValueTask<RuleOutcome> EvaluateAsync(
        LoanApplication input, CountryInParameters parameters, CancellationToken ct) =>
        ValueTask.FromResult(
            parameters.Countries.Contains(input.Applicant.CountryCode, StringComparer.OrdinalIgnoreCase)
                ? RuleOutcome.Satisfied()
                : RuleOutcome.NotSatisfied(
                    $"{input.Applicant.CountryCode} is not in [{string.Join(", ", parameters.Countries)}]"));
}
