namespace RulesEngine.Infrastructure.Files;

/// <summary>One problem in a rule-set file or in the folder.</summary>
/// <param name="File">Name of the file, or the folder when the problem is the folder.</param>
/// <param name="Location">Where in the file; empty for the file as a whole.</param>
/// <param name="Message">What is wrong.</param>
public sealed record RuleSetFileError(string File, string Location, string Message)
{
    public override string ToString() =>
        Location.Length == 0 ? $"{File}: {Message}" : $"{File}: {Location}: {Message}";
}
