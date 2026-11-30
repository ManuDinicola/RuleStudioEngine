using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;
using RulesEngine.Domain;

namespace RulesEngine.Infrastructure.RuleSets;

/// <summary>Every rule set of one successful load, and the versions that could not be loaded. Immutable.</summary>
internal sealed class RuleSetSnapshot
{
    // Versions of each id in ascending order.
    private readonly FrozenDictionary<string, LoadedRuleSet[]> _byId;

    // Highest unavailable version of each id, and every unavailable version.
    private readonly FrozenDictionary<string, int> _highestUnavailable;
    private readonly FrozenSet<(string Id, int Version)> _unavailable;

    /// <param name="ruleSets">The valid rule sets.</param>
    /// <param name="unavailable">
    /// Versions that exist but failed validation (PostgreSQL source only). They are never served, and a lower version
    /// is never served in their place.
    /// </param>
    public RuleSetSnapshot(
        IEnumerable<LoadedRuleSet> ruleSets, IEnumerable<(string Id, int Version)>? unavailable = null)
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

        _unavailable = (unavailable ?? []).ToFrozenSet();
        _highestUnavailable = _unavailable
            .GroupBy(key => key.Id, StringComparer.Ordinal)
            .ToFrozenDictionary(group => group.Key, group => group.Max(key => key.Version), StringComparer.Ordinal);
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

        if (version is null && loaded is not null && IsUnavailable(id, null))
        {
            loaded = null;
        }

        return loaded is not null;
    }

    public bool IsUnavailable(string id, int? version)
    {
        if (version is { } requested)
        {
            return _unavailable.Contains((id, requested));
        }

        return _highestUnavailable.TryGetValue(id, out var highest)
            && (!_byId.TryGetValue(id, out var versions) || versions[^1].RuleSet.Version < highest);
    }
}
