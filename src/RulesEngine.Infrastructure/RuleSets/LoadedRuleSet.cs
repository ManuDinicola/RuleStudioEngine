using System.Text.Json;
using RulesEngine.Domain;

namespace RulesEngine.Infrastructure.RuleSets;

/// <summary>A validated rule set with the document it came from.</summary>
internal sealed record LoadedRuleSet(RuleSet RuleSet, JsonElement Definition);
