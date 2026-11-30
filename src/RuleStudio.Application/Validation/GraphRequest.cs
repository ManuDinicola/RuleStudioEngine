using RuleStudio.Application.Graphs;
using RuleStudio.Application.Ports;
using RuleStudio.Application.RuleSets;
using RuleStudio.Domain;

namespace RuleStudio.Application.Validation;

/// <summary>The checks of a graph sent for a rule set, before anything is done with it. As for saving a draft.</summary>
internal static class GraphRequest
{
    /// <summary>The rule set, or why the request is refused. The graph's text must have been checked.</summary>
    public static async Task<(RuleSet? RuleSet, RuleSetResult<T>? Refusal)> CheckAsync<T>(
        IRuleSetStore store, string id, CanvasGraph? graph, CancellationToken ct)
    {
        if (RuleSetService.RefuseId<T>(id) is { } refused)
        {
            return (null, refused);
        }

        if (graph is null)
        {
            return (null, Invalid<T>("graph: required."));
        }

        var shape = GraphShapeCheck.Check(graph);
        if (shape.Count > 0)
        {
            return (null, new RuleSetResult<T>(default, RuleSetError.Invalid, "The graph is malformed.", shape));
        }

        if (await store.FindAsync(id, ct).ConfigureAwait(false) is not { } ruleSet)
        {
            return (null, new RuleSetResult<T>(default, RuleSetError.NotFound));
        }

        return graph.ContextSchema == ruleSet.ContextSchema
            ? (ruleSet, null)
            : (null, Invalid<T>($"contextSchema: must be '{ruleSet.ContextSchema}', as for the rule set."));
    }

    private static RuleSetResult<T> Invalid<T>(string detail) => new(default, RuleSetError.Invalid, detail);
}
