namespace RulesEngine.Infrastructure.Registry;

/// <summary>One or more rule classes cannot be registered. The service must not start.</summary>
public sealed class RuleRegistrationException : Exception
{
    public RuleRegistrationException(IReadOnlyList<string> errors)
        : base("Rule registration failed:" + string.Concat(errors.Select(error => $"{Environment.NewLine}- {error}"))) =>
        Errors = errors;

    /// <summary>Every problem found.</summary>
    public IReadOnlyList<string> Errors { get; }
}
