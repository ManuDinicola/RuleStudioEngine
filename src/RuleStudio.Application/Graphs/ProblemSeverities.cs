namespace RuleStudio.Application.Graphs;

/// <summary>The values of <see cref="Problem.Severity"/>.</summary>
public static class ProblemSeverities
{
    /// <summary>Blocks publishing.</summary>
    public const string Error = "error";

    /// <summary>Shown, but does not block publishing.</summary>
    public const string Warning = "warning";
}
