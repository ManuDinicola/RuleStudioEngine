using System.Text.Json;
using System.Text.Json.Serialization;

namespace RuleStudio.Domain;

/// <summary>A node on the canvas. Which optional members are set depends on its type.</summary>
/// <param name="Id">Node id, stable for the life of the graph. It becomes the expression node id.</param>
/// <param name="Type">One of <see cref="GraphNodeTypes"/>.</param>
/// <param name="Position">Where the node is drawn.</param>
/// <param name="Operator">Operator of a gate: <c>and</c>, <c>or</c>, <c>xor</c> or <c>not</c>.</param>
/// <param name="Condition">The pinned condition version of a condition node.</param>
/// <param name="Rule">The code rule id of a code rule node.</param>
/// <param name="Parameters">The parameters of a code rule node.</param>
public sealed record GraphNode(
    string Id,
    string Type,
    GraphPosition Position,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Operator,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ConditionRef? Condition,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Rule,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] JsonElement? Parameters);
