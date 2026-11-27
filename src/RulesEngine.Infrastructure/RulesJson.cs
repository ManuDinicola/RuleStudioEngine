using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace RulesEngine.Infrastructure;

/// <summary>JSON settings for binding rule inputs and parameters.</summary>
internal static class RulesJson
{
    /// <summary>For the request context: unknown fields are ignored.</summary>
    public static JsonSerializerOptions Context { get; } = Create(JsonUnmappedMemberHandling.Skip);

    /// <summary>For rule parameters: an unknown field is an error, so that a typo fails at load.</summary>
    public static JsonSerializerOptions Parameters { get; } = Create(JsonUnmappedMemberHandling.Disallow);

    private static JsonSerializerOptions Create(JsonUnmappedMemberHandling unmappedMembers)
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
            NumberHandling = JsonNumberHandling.Strict,
            RespectNullableAnnotations = true,
            RespectRequiredConstructorParameters = true,
            UnmappedMemberHandling = unmappedMembers,
            AllowOutOfOrderMetadataProperties = true,
            TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
        };
        options.MakeReadOnly();
        return options;
    }
}
