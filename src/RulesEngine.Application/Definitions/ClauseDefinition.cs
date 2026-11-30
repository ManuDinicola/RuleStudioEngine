using System.Text.Json;

namespace RulesEngine.Application.Definitions;

/// <summary>One clause of a condition as written: <c>field operator value</c>.</summary>
/// <param name="Location">Where the clause is in its source.</param>
/// <param name="Field">Dot path into the context; null when the reader already reported it.</param>
/// <param name="Operator">Name of the operator; null when the reader already reported it.</param>
/// <param name="Value">The value as written; null when the clause has none (a JSON <c>null</c> is a value).</param>
public sealed record ClauseDefinition(string Location, string? Field, string? Operator, JsonElement? Value);
