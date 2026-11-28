using System.Text.Json;

namespace RuleStudio.Application.Conditions;

/// <summary>A quick test: a definition, saved or not, and a context to try it on.</summary>
/// <param name="ContextSchema">Id of a context schema of the engine.</param>
/// <param name="Match"><c>all</c> or <c>any</c>.</param>
/// <param name="Clauses">The JSON array of clauses.</param>
/// <param name="Context">The context. It is never stored or logged.</param>
public sealed record ConditionTest(string? ContextSchema, string? Match, JsonElement Clauses, JsonElement Context);
