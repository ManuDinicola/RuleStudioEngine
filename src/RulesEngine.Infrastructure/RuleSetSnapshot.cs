using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;
using RulesEngine.Domain;

namespace RulesEngine.Infrastructure;

/// <summary>Every rule set of one successful load. Immutable.</summary>
internal sealed class RuleSetSnapshot
{
    // Versions of each id in ascending order.
    private readonly FrozenDictionary<string, RuleSet[]> _byId;

    public RuleSetSnapshot(IEnumerable<RuleSet> ruleSets)
    {
        RuleSet[] sorted =
        [
            .. ruleSets
                .OrderBy(ruleSet => ruleSet.Id, StringComparer.Ordinal)
                .ThenBy(ruleSet => ruleSet.Version),
        ];

        RuleSets = Array.AsReadOnly(sorted);
        _byId = sorted
            .GroupBy(ruleSet => ruleSet.Id, StringComparer.Ordinal)
            .ToFrozenDictionary(group => group.Key, group => group.ToArray(), StringComparer.Ordinal);
    }

    public static RuleSetSnapshot Empty { get; } = new([]);

    public IReadOnlyList<RuleSet> RuleSets { get; }

    public bool TryGet(string id, int? version, [NotNullWhen(true)] out RuleSet? ruleSet)
    {
        ruleSet = !_byId.TryGetValue(id, out var versions)
            ? null
            : version is null
                ? versions[^1]
                : Array.Find(versions, candidate => candidate.Version == version);

        return ruleSet is not null;
    }
}
