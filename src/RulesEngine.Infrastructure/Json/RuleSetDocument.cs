using System.Text.Json;
using RulesEngine.Application.Definitions;
using RulesEngine.Domain;

namespace RulesEngine.Infrastructure.Json;

/// <summary>A rule-set file as written. A member is null when it was missing or unreadable.</summary>
/// <param name="Id">Rule set id.</param>
/// <param name="Version">Rule set version.</param>
/// <param name="Description">Optional description.</param>
/// <param name="Mode">Evaluation mode.</param>
/// <param name="ContextSchema">Id of the context schema, not yet looked up.</param>
/// <param name="Expression">The expression, before validation.</param>
/// <param name="Json">The whole document, kept so that it can be returned as written.</param>
internal sealed record RuleSetDocument(
    string? Id,
    int? Version,
    string? Description,
    EvaluationMode Mode,
    string? ContextSchema,
    NodeDefinition? Expression,
    JsonElement Json);
