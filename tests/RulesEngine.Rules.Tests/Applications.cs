namespace RulesEngine.Rules.Tests;

internal static class Applications
{
    public static LoanApplication With(
        int age = 34, string countryCode = "BE", bool isBlacklisted = false, bool hasGuarantor = false) =>
        new()
        {
            Applicant = new Applicant { Age = age, CountryCode = countryCode, IsBlacklisted = isBlacklisted },
            Amount = 25000m,
            HasGuarantor = hasGuarantor,
        };
}
