using System.ComponentModel.DataAnnotations;

namespace RulesEngine.Rules.Tests;

public sealed class ParameterValidationTests
{
    [Theory]
    [InlineData(0, true)]
    [InlineData(150, true)]
    [InlineData(-1, false)]
    [InlineData(151, false)]
    public void Minimum_age_must_be_between_0_and_150(int age, bool valid) =>
        Assert.Equal(valid, IsValid(new MinimumAgeParameters { MinimumAge = age }));

    [Theory]
    [InlineData(true, "BE")]
    [InlineData(true, "be")]
    [InlineData(true, "BE", "LU")]
    [InlineData(false)]
    [InlineData(false, "BEL")]
    [InlineData(false, "B")]
    [InlineData(false, "B1")]
    [InlineData(false, "")]
    [InlineData(false, "ÉÉ")]
    [InlineData(false, "BE", null)]
    public void Countries_must_be_a_non_empty_list_of_two_letter_codes(bool valid, params string?[] countries) =>
        Assert.Equal(valid, IsValid(new CountryInParameters { Countries = countries! }));

    [Fact]
    public void A_null_country_list_is_invalid() =>
        Assert.False(IsValid(new CountryInParameters { Countries = null! }));

    private static bool IsValid(object parameters) =>
        Validator.TryValidateObject(parameters, new ValidationContext(parameters), null, validateAllProperties: true);
}
