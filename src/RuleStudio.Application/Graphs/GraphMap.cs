using RuleStudio.Domain;

namespace RuleStudio.Application.Graphs;

/// <summary>
/// The nodes and edges of a well-formed graph (one that passes <see cref="GraphShapeCheck"/>) indexed for walking.
/// Every walk is iterative, so a deep graph cannot overflow the stack.
/// </summary>
internal sealed class GraphMap
{
    private readonly Dictionary<string, int> _indexes;

    public GraphMap(CanvasGraph graph)
    {
        Nodes = graph.Nodes;
        _indexes = new Dictionary<string, int>(Nodes.Count, StringComparer.Ordinal);
        var inputs = new List<GraphEdge>[Nodes.Count];
        var outputs = new List<GraphEdge>[Nodes.Count];
        for (var i = 0; i < Nodes.Count; i++)
        {
            _indexes.Add(Nodes[i].Id, i);
            inputs[i] = [];
            outputs[i] = [];
        }

        foreach (var edge in graph.Edges)
        {
            inputs[IndexOf(edge.Target)].Add(edge);
            outputs[IndexOf(edge.Source)].Add(edge);
        }

        Inputs = inputs;
        Outputs = outputs;
        Decision = IndexOf(CanvasGraph.DecisionNodeId);
    }

    public IReadOnlyList<GraphNode> Nodes { get; }

    /// <summary>The edges into each node, by node index, in the order of the edge list.</summary>
    public IReadOnlyList<List<GraphEdge>> Inputs { get; }

    /// <summary>The edges out of each node, by node index, in the order of the edge list.</summary>
    public IReadOnlyList<List<GraphEdge>> Outputs { get; }

    public int Decision { get; }

    public int IndexOf(string nodeId) => _indexes[nodeId];

    /// <summary>Which nodes reach the decision by following edges, by node index. The decision is attached.</summary>
    public bool[] Attached()
    {
        var attached = new bool[Nodes.Count];
        attached[Decision] = true;
        var pending = new Stack<int>([Decision]);
        while (pending.TryPop(out var index))
        {
            foreach (var edge in Inputs[index])
            {
                var source = IndexOf(edge.Source);
                if (!attached[source])
                {
                    attached[source] = true;
                    pending.Push(source);
                }
            }
        }

        return attached;
    }

    /// <summary>
    /// The nodes where a depth-first walk along the edges comes back to a node it is still inside: at least one
    /// node of every cycle, and only nodes on cycles.
    /// </summary>
    public bool[] CycleEntries()
    {
        const byte Unseen = 0, Open = 1, Done = 2;
        var state = new byte[Nodes.Count];
        var entries = new bool[Nodes.Count];
        var path = new Stack<(int Node, int NextEdge)>();
        for (var start = 0; start < Nodes.Count; start++)
        {
            if (state[start] != Unseen)
            {
                continue;
            }

            state[start] = Open;
            path.Push((start, 0));
            while (path.TryPop(out var top))
            {
                var outputs = Outputs[top.Node];
                if (top.NextEdge == outputs.Count)
                {
                    state[top.Node] = Done;
                    continue;
                }

                path.Push((top.Node, top.NextEdge + 1));
                var target = IndexOf(outputs[top.NextEdge].Target);
                if (state[target] == Open)
                {
                    entries[target] = true;
                }
                else if (state[target] == Unseen)
                {
                    state[target] = Open;
                    path.Push((target, 0));
                }
            }
        }

        return entries;
    }
}
