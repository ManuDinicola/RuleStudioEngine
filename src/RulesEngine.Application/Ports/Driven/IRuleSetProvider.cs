using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using RulesEngine.Domain;

namespace RulesEngine.Application.Ports.Driven;

/// <summary>
/// The loaded rule sets. A returned rule set never changes, so an evaluation keeps the version it started with.
/// </summary>
public interface IRuleSetProvider
{
    /// <summary>Every loaded rule set, sorted by id and then version. Unavailable versions are not listed.</summary>
    IReadOnlyList<RuleSet> RuleSets { get; }

    /// <summary>Whether the rule sets have been loaded once. Until then the service is not ready.</summary>
    bool IsLoaded { get; }

    /// <summary>
    /// Finds a rule set by its case-sensitive id. Without a version, the highest loaded one is returned.
    /// </summary>
    bool TryGet(string id, int? version, [NotNullWhen(true)] out RuleSet? ruleSet);

    /// <summary>
    /// Finds the definition of a rule set as it was written, with the same lookup rules as <see cref="TryGet"/>.
    /// </summary>
    bool TryGetDefinition(string id, int? version, out JsonElement definition);

    /// <summary>
    /// Whether the lookup of <see cref="TryGet"/> finds a version that exists but cannot be served, because it failed
    /// validation or because nothing has been loaded yet. Without a version this is about the highest version: a lower
    /// one is never served in its place.
    /// </summary>
    bool IsUnavailable(string id, int? version);
}
