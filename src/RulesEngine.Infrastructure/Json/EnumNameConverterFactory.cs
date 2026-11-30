using System.Text.Json;
using System.Text.Json.Serialization;

namespace RulesEngine.Infrastructure.Json;

/// <summary>
/// Reads and writes enums as their names with the built-in converter, except an enum type that declares its own
/// <c>[JsonConverter]</c>. A converter in the options would otherwise take precedence over that attribute.
/// </summary>
internal sealed class EnumNameConverterFactory : JsonConverterFactory
{
    private readonly JsonStringEnumConverter _names = new(namingPolicy: null, allowIntegerValues: false);

    public override bool CanConvert(Type typeToConvert) =>
        typeToConvert.IsEnum && !typeToConvert.IsDefined(typeof(JsonConverterAttribute), inherit: false);

    public override JsonConverter? CreateConverter(Type typeToConvert, JsonSerializerOptions options) =>
        _names.CreateConverter(typeToConvert, options);
}
