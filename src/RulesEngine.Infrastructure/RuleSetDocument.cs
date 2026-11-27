using RulesEngine.Application;
using RulesEngine.Domain;

namespace RulesEngine.Infrastructure;

/// <summary>A rule-set file as written. A member is null when it was missing or unreadable.</summary>
internal sealed record RuleSetDocument(
    string? Id, int? Version, string? Description, EvaluationMode Mode, NodeDefinition? Expression);
