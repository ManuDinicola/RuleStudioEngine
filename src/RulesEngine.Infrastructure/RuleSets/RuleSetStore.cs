using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using RulesEngine.Application.Ports.Driven;
using RulesEngine.Domain;

namespace RulesEngine.Infrastructure.RuleSets;

/// <summary>Holds the current snapshot and replaces it atomically.</summary>
internal sealed class RuleSetStore : IRuleSetProvider
{
    // Null until the first successful load.
    private volatile RuleSetSnapshot? _snapshot;

    public IReadOnlyList<RuleSet> RuleSets => Current.RuleSets;

    public bool IsLoaded => _snapshot is not null;

    private RuleSetSnapshot Current => _snapshot ?? RuleSetSnapshot.Empty;

    public bool TryGet(string id, int? version, [NotNullWhen(true)] out RuleSet? ruleSet)
    {
        ruleSet = Current.TryGet(id, version, out var loaded) ? loaded.RuleSet : null;
        return ruleSet is not null;
    }

    public bool TryGetDefinition(string id, int? version, out JsonElement definition)
    {
        var found = Current.TryGet(id, version, out var loaded);
        definition = found ? loaded!.Definition : default;
        return found;
    }

    // Before the first load nothing is known, so no rule set can be said not to exist.
    public bool IsUnavailable(string id, int? version) =>
        _snapshot is not { } snapshot || snapshot.IsUnavailable(id, version);

    public void Replace(RuleSetSnapshot snapshot) => _snapshot = snapshot;
}
