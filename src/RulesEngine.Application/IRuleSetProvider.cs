using System.Diagnostics.CodeAnalysis;
using RulesEngine.Domain;

namespace RulesEngine.Application;

/// <summary>
/// The loaded rule sets. A returned rule set never changes, so an evaluation keeps the version it started with.
/// </summary>
public interface IRuleSetProvider
{
    /// <summary>Every loaded rule set, sorted by id and then version.</summary>
    IReadOnlyList<RuleSet> RuleSets { get; }

    /// <summary>
    /// Finds a rule set by its case-sensitive id. Without a version, the highest loaded one is returned.
    /// </summary>
    bool TryGet(string id, int? version, [NotNullWhen(true)] out RuleSet? ruleSet);
}
