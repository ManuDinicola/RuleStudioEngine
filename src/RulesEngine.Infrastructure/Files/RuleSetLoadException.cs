namespace RulesEngine.Infrastructure.Files;

/// <summary>The rule sets cannot be loaded. The service must not start.</summary>
public sealed class RuleSetLoadException : Exception
{
    public RuleSetLoadException(IReadOnlyList<RuleSetFileError> errors)
        : base("Rule sets could not be loaded:"
            + string.Concat(errors.Select(error => $"{Environment.NewLine}- {error}"))) =>
        Errors = errors;

    /// <summary>Every problem found, in every file.</summary>
    public IReadOnlyList<RuleSetFileError> Errors { get; }
}
