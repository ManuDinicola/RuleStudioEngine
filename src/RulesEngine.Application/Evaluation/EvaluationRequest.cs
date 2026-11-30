using System.Text.Json;
using RulesEngine.Domain;

namespace RulesEngine.Application.Evaluation;

/// <summary>What to evaluate. Exactly one of the rule set id and the inline expression is set.</summary>
/// <param name="RuleSetId">Id of a loaded rule set.</param>
/// <param name="RuleSetVersion">Version of that rule set; null means the highest.</param>
/// <param name="Expression">An inline expression.</param>
/// <param name="Context">The facts to evaluate; may be undefined when the caller sent none.</param>
/// <param name="Mode">Overrides the rule set's evaluation mode.</param>
public sealed record EvaluationRequest(
    string? RuleSetId, int? RuleSetVersion, JsonElement? Expression, JsonElement Context, EvaluationMode? Mode)
{
    /// <summary>
    /// Id of the context schema of an inline expression. Required with <see cref="Expression"/>; a rule set names its
    /// own.
    /// </summary>
    public string? ContextSchema { get; init; }
}
