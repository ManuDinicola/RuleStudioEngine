using System.Text.Json;

namespace RulesEngine.Api;

/// <summary>Either the JSON object of a request body, or the problem to return.</summary>
internal sealed record RequestBodyRead(JsonElement Json, IResult? Problem);
