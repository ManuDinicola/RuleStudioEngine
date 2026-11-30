using System.ComponentModel.DataAnnotations;

namespace RulesEngine.Rules;

public sealed record CountryInParameters
{
    [Required]
    [MinLength(1)]
    [CountryCodes]
    public required IReadOnlyList<string> Countries { get; init; }
}
