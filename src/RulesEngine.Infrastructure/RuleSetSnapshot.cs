using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;
using RulesEngine.Domain;

namespace RulesEngine.Infrastructure;

/// <summary>Every rule set of one successful load. Immutable.</summary>
internal sealed class RuleSetSnapshot
{
    // Versions of each id in ascending order.
    private readonly FrozenDictionary<string, LoadedRuleSet[]> _byId;

    public RuleSetSnapshot(IEnumerable<LoadedRuleSet> ruleSets)
    {
        LoadedRuleSet[] sorted =
        [
            .. ruleSets
                .OrderBy(loaded => loaded.RuleSet.Id, StringComparer.Ordinal)
                .ThenBy(loaded => loaded.RuleSet.Version),
        ];

        RuleSets = Array.AsReadOnly(sorted.Select(loaded => loaded.RuleSet).ToArray());
        _byId = sorted
            .GroupBy(loaded => loaded.RuleSet.Id, StringComparer.Ordinal)
            .ToFrozenDictionary(group => group.Key, group => group.ToArray(), StringComparer.Ordinal);
    }

    public static RuleSetSnapshot Empty { get; } = new([]);

    public IReadOnlyList<RuleSet> RuleSets { get; }

    public bool TryGet(string id, int? version, [NotNullWhen(true)] out LoadedRuleSet? loaded)
    {
        loaded = !_byId.TryGetValue(id, out var versions)
            ? null
            : version is null
                ? versions[^1]
                : Array.Find(versions, candidate => candidate.RuleSet.Version == version);

        return loaded is not null;
    }
}
