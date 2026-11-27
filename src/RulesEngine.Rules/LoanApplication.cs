namespace RulesEngine.Rules;

public sealed record LoanApplication
{
    public required Applicant Applicant { get; init; }

    public required decimal Amount { get; init; }

    public bool HasGuarantor { get; init; }
}
