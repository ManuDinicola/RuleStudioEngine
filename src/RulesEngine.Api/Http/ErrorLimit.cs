using System.Globalization;
using RulesEngine.Application.Contexts;
using RulesEngine.Application.Validation;

namespace RulesEngine.Api.Http;

/// <summary>
/// Limits the errors of a response, so that a hostile request cannot produce a response many times its size. The
/// first errors are listed, followed by one entry saying how many are left out.
/// </summary>
internal static class ErrorLimit
{
    private const int MaxErrors = 100;

    public static IReadOnlyList<ValidationError> Apply(IReadOnlyList<ValidationError> errors) =>
        Apply(errors, summary => new ValidationError("", summary));

    public static IReadOnlyList<ContextError> Apply(IReadOnlyList<ContextError> errors) =>
        Apply(errors, summary => new ContextError("", summary, []));

    private static IReadOnlyList<T> Apply<T>(IReadOnlyList<T> errors, Func<string, T> summarise)
    {
        if (errors.Count <= MaxErrors)
        {
            return errors;
        }

        var left = errors.Count - MaxErrors;
        var summary = left == 1
            ? "1 more error is not shown"
            : string.Create(CultureInfo.InvariantCulture, $"{left} more errors are not shown");

        return [.. errors.Take(MaxErrors), summarise(summary)];
    }
}
