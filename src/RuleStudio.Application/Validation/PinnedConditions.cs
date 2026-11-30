using RuleStudio.Application.Conditions;
using RuleStudio.Application.Graphs;
using RuleStudio.Application.Ports;
using RuleStudio.Domain;

namespace RuleStudio.Application.Validation;

/// <summary>The stored versions of the conditions a graph uses, read at once.</summary>
internal sealed class PinnedConditions
{
    private readonly Dictionary<ConditionRef, ConditionDefinition> _definitions = [];
    private readonly Dictionary<string, int> _latest = new(StringComparer.Ordinal);

    private PinnedConditions(IEnumerable<ConditionVersion> versions)
    {
        foreach (var version in versions)
        {
            _definitions.Add(
                new ConditionRef(version.ConditionId, version.Version),
                new ConditionDefinition(
                    version.Definition.GetProperty("match").GetString()!,
                    version.Definition.GetProperty("clauses")));
            _latest[version.ConditionId] = Math.Max(version.Version, _latest.GetValueOrDefault(version.ConditionId));
        }
    }

    /// <param name="store">The conditions.</param>
    /// <param name="graph">A well-formed graph.</param>
    /// <param name="ct">Cancellation.</param>
    public static async Task<PinnedConditions> LoadAsync(
        IConditionStore store, CanvasGraph graph, CancellationToken ct)
    {
        string[] ids =
        [
            .. graph.Nodes
                .Where(node => node.Type == GraphNodeTypes.Condition)
                .Select(node => node.Condition!.Id)
                .Distinct(StringComparer.Ordinal),
        ];
        return new PinnedConditions(
            ids.Length == 0 ? [] : await store.FindVersionsAsync(ids, ct).ConfigureAwait(false));
    }

    /// <summary>The content of a version, as <see cref="ExpressionBuilder.Build"/> asks for it.</summary>
    public ConditionDefinition? Find(ConditionRef reference) => _definitions.GetValueOrDefault(reference);

    /// <summary>The latest version, when the pinned one exists and is older.</summary>
    public int? NewerVersion(ConditionRef reference) =>
        _definitions.ContainsKey(reference) && _latest[reference.Id] > reference.Version
            ? _latest[reference.Id]
            : null;
}
