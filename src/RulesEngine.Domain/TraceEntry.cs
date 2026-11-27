namespace RulesEngine.Domain;

/// <summary>The outcome of one node.</summary>
/// <param name="Path">Chain of sibling order values from the root; the root is <c>/</c>.</param>
/// <param name="Node">Operator name or rule id.</param>
/// <param name="Result">Outcome of the node.</param>
/// <param name="Reason">Reason given by a rule. Always null on groups.</param>
public sealed record TraceEntry(string Path, string Node, TraceResult Result, string? Reason = null)
{
    /// <summary>Id of the node, when it has one.</summary>
    public string? NodeId { get; init; }
}
