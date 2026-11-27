using RulesEngine.Domain;

namespace RulesEngine.Rules;

[Rule("applicant.is-blacklisted", "Applicant is blacklisted")]
public sealed class IsBlacklistedRule : IRule<LoanApplication, NoParameters>
{
    public ValueTask<RuleOutcome> EvaluateAsync(
        LoanApplication input, NoParameters parameters, CancellationToken ct) =>
        ValueTask.FromResult(new RuleOutcome(input.Applicant.IsBlacklisted));
}
