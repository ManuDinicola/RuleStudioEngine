using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using System.Text.Json.Serialization.Metadata;
using RulesEngine.Application.Contexts;
using RulesEngine.Application.Ports.Driven;
using RulesEngine.Application.Rules;

namespace RulesEngine.Infrastructure.Json;

/// <summary>Exports schemas with the same JSON settings that binding uses.</summary>
public sealed class JsonRuleSchemaProvider : IRuleSchemaProvider
{
    // The context settings, without the computed members a context can never set. They must be gone before the export:
    // a '$ref' may point to wherever the exporter first described a type.
    private static readonly JsonSerializerOptions ContextJson = new(RulesJson.Context)
    {
        TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { RemoveMembersThatAreNeverRead } },
    };

    private static readonly JsonSchemaExporterOptions ParameterOptions = new()
    {
        TreatNullObliviousAsNonNullable = true,
    };

    private static readonly JsonSchemaExporterOptions ContextOptions = new()
    {
        TreatNullObliviousAsNonNullable = true,
        TransformSchemaNode = DescribeField,
    };

    /// <inheritdoc />
    public JsonNode DescribeContext(ContextSchemaDescriptor schema)
    {
        ArgumentNullException.ThrowIfNull(schema);

        return ContextJson.GetJsonSchemaAsNode(schema.ClrType, ContextOptions);
    }

    /// <inheritdoc />
    public JsonNode DescribeParameters(RuleDescriptor rule)
    {
        ArgumentNullException.ThrowIfNull(rule);

        return RulesJson.Parameters.GetJsonSchemaAsNode(rule.ParametersType, ParameterOptions);
    }

    // Condition operators follow from a field's type, so every field must state one plain type.
    private static JsonNode DescribeField(JsonSchemaExporterContext context, JsonNode node)
    {
        // A member with its own converter is exported as 'true': nothing is known about it.
        if (node is not JsonObject schema)
        {
            return node;
        }

        var underlying = Nullable.GetUnderlyingType(context.TypeInfo.Type);
        var type = underlying ?? context.TypeInfo.Type;

        if (type.IsEnum)
        {
            // The exporter lists the names of an enum without saying that they are strings.
            if (schema.ContainsKey("enum") && !schema.ContainsKey("type"))
            {
                schema.Insert(0, "type", TypeName("string", underlying is not null));
            }
        }
        else if (NumberType(type) is { } number && !schema.ContainsKey("$ref"))
        {
            // Number handling on a member adds a string alternative, which the field type must not have.
            schema.Remove("pattern");
            schema.Remove("anyOf");
            schema["type"] = TypeName(number, underlying is not null);
        }

        return schema;
    }

    private static JsonNode TypeName(string name, bool nullable) =>
        nullable ? new JsonArray(name, "null") : JsonValue.Create(name);

    private static string? NumberType(Type type) => Type.GetTypeCode(type) switch
    {
        TypeCode.SByte or TypeCode.Byte or TypeCode.Int16 or TypeCode.UInt16 or TypeCode.Int32 or TypeCode.UInt32
            or TypeCode.Int64 or TypeCode.UInt64 => "integer",
        TypeCode.Single or TypeCode.Double or TypeCode.Decimal => "number",
        _ when type == typeof(Int128) || type == typeof(UInt128) => "integer",
        _ when type == typeof(Half) => "number",
        _ => null,
    };

    private static void RemoveMembersThatAreNeverRead(JsonTypeInfo typeInfo)
    {
        if (typeInfo.Kind != JsonTypeInfoKind.Object)
        {
            return;
        }

        // Only a configured contract knows which members a constructor sets, so the binding contract decides.
        var bound = RulesJson.Context.GetTypeInfo(typeInfo.Type);
        var unread = bound.Properties
            .Where(property => !JsonShape.IsRead(bound, property))
            .Select(property => property.Name)
            .ToHashSet(StringComparer.Ordinal);

        for (var index = typeInfo.Properties.Count - 1; index >= 0; index--)
        {
            if (unread.Contains(typeInfo.Properties[index].Name))
            {
                typeInfo.Properties.RemoveAt(index);
            }
        }
    }
}
