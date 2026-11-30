using System.ComponentModel.DataAnnotations;

namespace RulesEngine.Rules;

/// <summary>
/// Every entry has the format of an ISO 3166-1 alpha-2 code: two ASCII letters. Whether the code is
/// assigned to a country is not checked. A null list is left to <see cref="RequiredAttribute"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class CountryCodesAttribute : ValidationAttribute
{
    public CountryCodesAttribute()
        : base("Every entry of {0} must be a two-letter country code.")
    {
    }

    public override bool IsValid(object? value) =>
        value is null
        || (value is IEnumerable<string?> codes
            && codes.All(code => code is { Length: 2 } && code.All(char.IsAsciiLetter)));
}
