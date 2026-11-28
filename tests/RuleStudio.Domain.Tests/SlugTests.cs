namespace RuleStudio.Domain.Tests;

public sealed class SlugTests
{
    [Theory]
    [InlineData("a")]
    [InlineData("7")]
    [InlineData("loan-approval")]
    [InlineData("applicant.is-adult")]
    [InlineData("a1.b2-c3")]
    public void Accepts_slugs(string value) => Assert.True(Slug.IsValid(value));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("Loan")]
    [InlineData("loan approval")]
    [InlineData("loan_approval")]
    [InlineData("-loan")]
    [InlineData("loan-")]
    [InlineData(".loan")]
    [InlineData("loan.")]
    [InlineData("loan..approval")]
    [InlineData("loan.-approval")]
    [InlineData("prêt")]
    [InlineData("loan\n")]
    [InlineData("loan/approval")]
    public void Rejects_everything_else(string? value) => Assert.False(Slug.IsValid(value));

    // Ids come from request bodies, so a long near-miss must not make the check backtrack.
    [Fact]
    public void Rejects_a_long_near_miss() => Assert.False(Slug.IsValid(new string('a', 100_000) + "!"));
}
