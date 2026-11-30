using System.Diagnostics.CodeAnalysis;
using RulesEngine.Application.Rules;

namespace RulesEngine.Application.Ports.Driven;

/// <summary>The rules available to expressions.</summary>
public interface IRuleRegistry
{
    /// <summary>All registered rules, sorted by id.</summary>
    IReadOnlyList<RuleDescriptor> Rules { get; }

    /// <summary>Finds a rule by its exact, case-sensitive id.</summary>
    bool TryGet(string id, [NotNullWhen(true)] out RuleDescriptor? rule);
}
