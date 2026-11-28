namespace RuleStudio.Domain;

/// <summary>
/// What the canvas editor stores for a draft or a published version. It may be incomplete: a half-built graph is a
/// valid value of this type.
/// </summary>
/// <param name="SchemaVersion">Version of the graph format.</param>
/// <param name="ContextSchema">Id of the context schema the rule set is built on.</param>
/// <param name="EvaluationMode">Evaluation mode by its engine name: <c>ShortCircuit</c> or <c>Full</c>.</param>
/// <param name="Nodes">The nodes on the canvas.</param>
/// <param name="Edges">The connections between them.</param>
public sealed record CanvasGraph(
    int SchemaVersion,
    string ContextSchema,
    string EvaluationMode,
    IReadOnlyList<GraphNode> Nodes,
    IReadOnlyList<GraphEdge> Edges)
{
    /// <summary>The format version this code writes.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>The fixed id of the decision node.</summary>
    public const string DecisionNodeId = "decision";

    /// <summary>The graph of a new rule set: only the decision, with nothing connected to it.</summary>
    /// <param name="contextSchema">Id of the context schema of the rule set.</param>
    /// <returns>A short-circuit graph with the decision at the origin.</returns>
    public static CanvasGraph Empty(string contextSchema) => new(
        CurrentSchemaVersion,
        contextSchema,
        EvaluationModes.ShortCircuit,
        [new GraphNode(DecisionNodeId, GraphNodeTypes.Decision, new GraphPosition(0, 0), null, null, null, null)],
        []);
}
