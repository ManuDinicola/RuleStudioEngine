namespace RulesEngine.Domain;

/// <summary>A rule threw during evaluation. No decision exists.</summary>
/// <param name="ruleId">Id of the failing rule.</param>
/// <param name="path">Path of the failing node.</param>
/// <param name="innerException">The exception thrown by the rule.</param>
/// <param name="nodeId">Id of the failing node, when it has one.</param>
public sealed class RuleFailedException(string ruleId, string path, Exception innerException, string? nodeId = null)
    : Exception($"Rule '{ruleId}' at '{path}' failed.", innerException)
{
    /// <summary>Id of the failing rule.</summary>
    public string RuleId { get; } = ruleId;

    /// <summary>Path of the failing node.</summary>
    public string Path { get; } = path;

    /// <summary>Id of the failing node, when it has one.</summary>
    public string? NodeId { get; } = nodeId;
}
