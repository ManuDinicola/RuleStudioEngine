using System.Text.Json.Nodes;

namespace RuleStudio.Application.Engine;

/// <summary>A rule-set definition as the engine reads it (SPEC 1 section 5).</summary>
/// <param name="Id">Rule set id.</param>
/// <param name="Version">Version, 1 or more.</param>
/// <param name="ContextSchema">Id of the context schema of the expression.</param>
/// <param name="EvaluationMode"><c>ShortCircuit</c> or <c>Full</c>.</param>
/// <param name="Expression">
/// The expression in the engine format. For a stored <see cref="System.Text.Json.JsonElement"/>, use
/// <c>JsonObject.Create</c>, which works at any depth.
/// </param>
public sealed record EngineRuleSetDefinition(
    string Id, int Version, string ContextSchema, string EvaluationMode, JsonNode Expression);
