using RulesEngine.Domain;

namespace RulesEngine.Rules;

[Rule("loan.has-guarantor", "Loan has a guarantor", DisplayName = "Has guarantor")]
public sealed class HasGuarantorRule : IRule<LoanApplication, NoParameters>
{
    public ValueTask<RuleOutcome> EvaluateAsync(
        LoanApplication input, NoParameters parameters, CancellationToken ct) =>
        ValueTask.FromResult(new RuleOutcome(input.HasGuarantor));
}
