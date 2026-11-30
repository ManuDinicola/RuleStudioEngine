using RulesEngine.Domain;

namespace RulesEngine.Application.Definitions;

/// <summary>A group node as written.</summary>
/// <param name="Location">Where the node is in its source.</param>
/// <param name="Order">Running order among siblings, when one was given.</param>
/// <param name="Operator">Operator of the group.</param>
/// <param name="Children">Children as written; null when the reader already reported them.</param>
public sealed record GroupDefinition(
    string Location, int? Order, LogicalOperator Operator, IReadOnlyList<NodeDefinition>? Children)
    : NodeDefinition(Location, Order);
