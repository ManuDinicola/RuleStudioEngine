using System.Diagnostics.CodeAnalysis;
using RulesEngine.Application;
using RulesEngine.Domain;

namespace RulesEngine.Infrastructure;

/// <summary>Holds the current snapshot and replaces it atomically.</summary>
internal sealed class RuleSetStore : IRuleSetProvider
{
    private volatile RuleSetSnapshot _snapshot = RuleSetSnapshot.Empty;

    public IReadOnlyList<RuleSet> RuleSets => _snapshot.RuleSets;

    public bool TryGet(string id, int? version, [NotNullWhen(true)] out RuleSet? ruleSet) =>
        _snapshot.TryGet(id, version, out ruleSet);

    public void Replace(RuleSetSnapshot snapshot) => _snapshot = snapshot;
}
