using System.Text.Json;

namespace RuleStudio.Application.Graphs;

/// <summary>The content of one condition version, as the engine receives it inline (SPEC 2 section 5.4).</summary>
/// <param name="Match"><c>all</c> or <c>any</c>.</param>
/// <param name="Clauses">The JSON array of clauses, copied as it is. The engine validates it.</param>
public sealed record ConditionDefinition(string Match, JsonElement Clauses);
