using RulesEngine.Domain;

namespace RulesEngine.Rules;

[ContextSchema("loan-application", "Loan application")]
public sealed record LoanApplication
{
    public required Applicant Applicant { get; init; }

    public required decimal Amount { get; init; }

    public bool HasGuarantor { get; init; }
}
