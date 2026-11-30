namespace RulesEngine.Application.Definitions;

/// <summary>A condition node as written: a pinned version of a no-code condition, with its clauses inlined.</summary>
/// <param name="Location">Where the node is in its source.</param>
/// <param name="Order">Running order among siblings, when one was given.</param>
/// <param name="ConditionId">Id of the condition; null when the reader already reported it.</param>
/// <param name="Version">Version of the condition; null when the reader already reported it.</param>
/// <param name="Match"><c>all</c> or <c>any</c> as written; null when the reader already reported it.</param>
/// <param name="Clauses">The clauses as written; null when the reader already reported them.</param>
public sealed record ConditionDefinition(
    string Location,
    int? Order,
    string? ConditionId,
    int? Version,
    string? Match,
    IReadOnlyList<ClauseDefinition>? Clauses)
    : NodeDefinition(Location, Order);
