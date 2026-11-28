using System.Text.Json.Serialization;

namespace RuleStudio.Domain;

/// <summary>A connection from the output of one node to an input of another.</summary>
/// <param name="Id">Edge id.</param>
/// <param name="Source">Id of the node that provides the value.</param>
/// <param name="Target">Id of the node that receives it.</param>
/// <param name="Order">Running order among the inputs of a gate. The edge into the decision has none.</param>
public sealed record GraphEdge(
    string Id,
    string Source,
    string Target,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Order);
