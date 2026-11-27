using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using RulesEngine.Application;
using RulesEngine.Domain;

namespace RulesEngine.Infrastructure;

/// <summary>Holds the current snapshot and replaces it atomically.</summary>
internal sealed class RuleSetStore : IRuleSetProvider
{
    private volatile RuleSetSnapshot _snapshot = RuleSetSnapshot.Empty;

    public IReadOnlyList<RuleSet> RuleSets => _snapshot.RuleSets;

    public bool TryGet(string id, int? version, [NotNullWhen(true)] out RuleSet? ruleSet)
    {
        ruleSet = _snapshot.TryGet(id, version, out var loaded) ? loaded.RuleSet : null;
        return ruleSet is not null;
    }

    public bool TryGetDefinition(string id, int? version, out JsonElement definition)
    {
        var found = _snapshot.TryGet(id, version, out var loaded);
        definition = found ? loaded!.Definition : default;
        return found;
    }

    public void Replace(RuleSetSnapshot snapshot) => _snapshot = snapshot;
}
