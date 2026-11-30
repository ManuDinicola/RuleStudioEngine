namespace RulesEngine.Infrastructure.Json;

/// <summary>A problem with one field of a JSON document. Never contains a value from the document.</summary>
internal readonly record struct JsonShapeError(string Field, string Message);
