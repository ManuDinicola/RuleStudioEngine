using System.Globalization;
using RuleStudio.Domain;

namespace RuleStudio.Application.Graphs;

/// <summary>
/// The structural checks that Studio runs on a canvas graph (SPEC 2 section 6.8): inputs of the decision and of the
/// gates, detached nodes, cycles and nodes with several outputs. Rule-level checks come from the engine.
/// </summary>
public static class StructuralValidator
{
    /// <summary>Validates a graph. All problems are reported together, in the order of the nodes.</summary>
    /// <param name="graph">The graph to validate.</param>
    /// <returns>
    /// The structural errors, each with its node id. An edge into a rule or a condition, or out of the decision, is a
    /// <c>definition-invalid</c> error. When the graph is malformed, only the problems of
    /// <see cref="GraphShapeCheck.Check"/> are returned.
    /// </returns>
    public static IReadOnlyList<Problem> Validate(CanvasGraph graph)
    {
        var shape = GraphShapeCheck.Check(graph);
        if (shape.Count > 0)
        {
            return shape;
        }

        return Validate(new GraphMap(graph));
    }

    /// <summary>Validates a well-formed graph.</summary>
    internal static List<Problem> Validate(GraphMap map)
    {
        var attached = map.Attached();
        var onCycles = map.CycleEntries();
        var problems = new List<Problem>();
        for (var i = 0; i < map.Nodes.Count; i++)
        {
            CheckInputs(problems, map, i);

            var node = map.Nodes[i];
            var outputs = map.Outputs[i].Count;
            if (outputs > 1)
            {
                Add(problems, ProblemCodes.NodeMultipleOutputs, node, Text($"The node has {outputs} output edges; it may have 1."));
            }

            if (!attached[i])
            {
                Add(problems, ProblemCodes.NodeDetached, node, "The node is not connected to the decision.");
            }

            if (onCycles[i])
            {
                Add(problems, ProblemCodes.GraphCycle, node, "The node is part of a cycle.");
            }
        }

        return problems;
    }

    private static void CheckInputs(List<Problem> problems, GraphMap map, int index)
    {
        var node = map.Nodes[index];
        var inputs = map.Inputs[index];
        switch (node.Type)
        {
            case GraphNodeTypes.Decision:
                foreach (var edge in map.Outputs[index])
                {
                    Add(problems, ProblemCodes.DefinitionInvalid, node, $"Edge '{edge.Id}' leaves the decision; the decision has no output.");
                }

                if (inputs.Count == 0)
                {
                    Add(problems, ProblemCodes.DecisionNoInput, node, "The decision has no input.");
                }
                else if (inputs.Count > 1)
                {
                    Add(problems, ProblemCodes.DefinitionInvalid, node, Text($"The decision has {inputs.Count} inputs; it accepts exactly 1."));
                }

                break;
            case GraphNodeTypes.Gate when node.Operator == GateOperators.Not:
                if (inputs.Count != 1)
                {
                    Add(problems, ProblemCodes.NotSingleInput, node, $"NOT has {Inputs(inputs.Count)}; it needs exactly 1.");
                }

                break;
            case GraphNodeTypes.Gate:
                if (inputs.Count < 2)
                {
                    Add(problems, ProblemCodes.GateMinInputs, node, $"{node.Operator!.ToUpperInvariant()} has {Inputs(inputs.Count)}; it needs at least 2.");
                }

                break;
            default:
                var kind = node.Type == GraphNodeTypes.Condition ? "a condition" : "a code rule";
                foreach (var edge in inputs)
                {
                    Add(problems, ProblemCodes.DefinitionInvalid, node, $"Edge '{edge.Id}' goes into {kind}; {kind} has no inputs.");
                }

                break;
        }
    }

    private static string Inputs(int count) => count == 1 ? "1 input" : Text($"{count} inputs");

    private static string Text(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);

    private static void Add(List<Problem> problems, string code, GraphNode node, string message) =>
        problems.Add(new Problem(code, ProblemSeverities.Error, node.Id, message));
}
