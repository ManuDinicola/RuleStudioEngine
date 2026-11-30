using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace RuleStudio.Domain;

/// <summary>The form of rule set and condition ids.</summary>
public static partial class Slug
{
    /// <summary>Tells whether a value is lower-case letters and digits, in parts joined by single dots or hyphens.</summary>
    /// <param name="value">The value to check.</param>
    /// <returns><see langword="true"/> when the value can be used as an id.</returns>
    public static bool IsValid([NotNullWhen(true)] string? value) => value is not null && Pattern().IsMatch(value);

    // \z, not $: in .NET, $ also matches before a final line feed, which the database check constraint rejects.
    [GeneratedRegex(@"^[a-z0-9]+([.-][a-z0-9]+)*\z", RegexOptions.CultureInvariant)]
    private static partial Regex Pattern();
}
