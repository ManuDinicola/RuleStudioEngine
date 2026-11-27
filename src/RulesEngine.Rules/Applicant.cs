namespace RulesEngine.Rules;

public sealed record Applicant
{
    public required int Age { get; init; }

    public required string CountryCode { get; init; }

    public bool IsBlacklisted { get; init; }
}
