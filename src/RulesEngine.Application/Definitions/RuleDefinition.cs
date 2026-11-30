using System.Text.Json;

namespace RulesEngine.Application.Definitions;

/// <summary>A rule node as written.</summary>
/// <param name="Location">Where the node is in its source.</param>
/// <param name="Order">Running order among siblings, when one was given.</param>
/// <param name="RuleId">Id of the rule; null when the reader already reported it.</param>
/// <param name="Parameters">Parameters as written, or null when the node has none.</param>
public sealed record RuleDefinition(string Location, int? Order, string? RuleId, JsonElement? Parameters)
    : NodeDefinition(Location, Order);
