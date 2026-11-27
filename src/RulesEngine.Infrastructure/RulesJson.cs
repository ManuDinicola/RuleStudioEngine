using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace RulesEngine.Infrastructure;

/// <summary>JSON settings for binding rule inputs and parameters.</summary>
internal static class RulesJson
{
    /// <summary>For the request context: unknown fields are ignored and enums are written as their names.</summary>
    public static JsonSerializerOptions Context { get; } =
        Create(JsonUnmappedMemberHandling.Skip, new JsonStringEnumConverter(null, allowIntegerValues: false));

    /// <summary>For rule parameters: an unknown field is an error, so that a typo fails at load.</summary>
    public static JsonSerializerOptions Parameters { get; } = Create(JsonUnmappedMemberHandling.Disallow);

    private static JsonSerializerOptions Create(
        JsonUnmappedMemberHandling unmappedMembers, params JsonConverter[] converters)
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
        foreach (var converter in converters)
        {
            options.Converters.Add(converter);
        }

        options.MakeReadOnly();
        return options;
    }
}
