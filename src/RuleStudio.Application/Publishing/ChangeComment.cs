using System.Globalization;
using RuleStudio.Application.RuleSets;

namespace RuleStudio.Application.Publishing;

/// <summary>The comment that says why a version was published or retired.</summary>
internal static class ChangeComment
{
    private const int MinLength = 5;
    private const int MaxLength = 2000;

    /// <summary>The comment without surrounding space, or nothing when it cannot be used.</summary>
    public static string? Accept(string? comment) =>
        comment?.Trim() is { Length: >= MinLength and <= MaxLength } trimmed && InputText.IsClean(trimmed)
            ? trimmed
            : null;

    public static RuleSetResult<T> Refusal<T>() => new(
        default,
        RuleSetError.Invalid,
        string.Create(
            CultureInfo.InvariantCulture,
            $"comment: required, {MinLength} to {MaxLength} characters, without U+0000."));
}
