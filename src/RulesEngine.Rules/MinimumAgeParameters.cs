using System.ComponentModel.DataAnnotations;

namespace RulesEngine.Rules;

public sealed record MinimumAgeParameters
{
    [Range(0, 150)]
    public required int MinimumAge { get; init; }
}
