using System.Text.Json;
using System.Text.Json.Serialization;

namespace RuleStudio.Application.ImportExport;

/// <summary>One version as a SPEC 1 rule-set definition, with its conditions inline.</summary>
/// <param name="Id">Rule set id.</param>
/// <param name="Version">Version number.</param>
/// <param name="Description">The rule set's description; left out without one, as the engine accepts no null.</param>
/// <param name="ContextSchema">Id of the context schema.</param>
/// <param name="EvaluationMode"><c>ShortCircuit</c> or <c>Full</c>.</param>
/// <param name="Expression">The expression in the engine format.</param>
public sealed record RuleSetExport(
    string Id,
    int Version,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Description,
    string ContextSchema,
    string EvaluationMode,
    JsonElement Expression);
