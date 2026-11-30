namespace RulesEngine.Application.Definitions;

/// <summary>A node the reader could not understand and already reported. It still counts as a child.</summary>
/// <param name="Location">Where the node is in its source.</param>
/// <param name="Order">Running order among siblings, when one was given.</param>
public sealed record UnreadableDefinition(string Location, int? Order) : NodeDefinition(Location, Order);
