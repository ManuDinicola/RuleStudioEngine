using System.Text.Json;

namespace RulesEngine.Api.Http;

/// <summary>Either the JSON object of a request body, or the problem to return.</summary>
internal sealed record RequestBodyRead(JsonElement Json, IResult? Problem);
