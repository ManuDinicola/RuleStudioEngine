using System.Text.Json;

namespace RulesEngine.Application.Contexts;

/// <summary>
/// Finds fields by dot path in an exported context schema. Property names match without regard to case, like
/// binding. Immutable and thread-safe.
/// </summary>
/// <param name="schema">The exported JSON schema of the context.</param>
internal sealed class ContextFields(JsonElement schema)
{
    /// <summary>The most segments a path may have.</summary>
    public const int MaxSegments = 32;

    // Bounds the '$ref' hops of one lookup, so that a reference cycle cannot loop.
    private const int MaxReferences = 64;

    /// <summary>Returns the field, or null when the path does not lead to one.</summary>
    public ContextField? Find(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        var segments = path.Split('.');
        if (segments.Length > MaxSegments || segments.Any(segment => segment.Length == 0))
        {
            return null;
        }

        var references = 0;
        var node = schema;
        var mayBeMissing = false;
        foreach (var segment in segments)
        {
            if (Resolve(node, ref references) is not { } parent || !IsNavigable(parent))
            {
                return null;
            }

            mayBeMissing |= IsNullable(node) || IsNullable(parent);
            if (FindProperty(parent, segment) is not { } property)
            {
                return null;
            }

            mayBeMissing |= !IsRequired(parent, property.Name);
            node = property.Value;
        }

        if (Resolve(node, ref references) is not { } field)
        {
            return null;
        }

        mayBeMissing |= IsNullable(node) || IsNullable(field);
        var kind = KindOf(field);
        return new ContextField(kind, mayBeMissing, kind == FieldKind.Enum ? EnumValuesOf(field) : []);
    }

    /// <summary>Follows <c>$ref</c> pointers into the same document; null when one cannot be followed.</summary>
    private JsonElement? Resolve(JsonElement node, ref int references)
    {
        while (node.ValueKind == JsonValueKind.Object
            && node.TryGetProperty("$ref", out var reference)
            && reference.ValueKind == JsonValueKind.String)
        {
            if (++references > MaxReferences || Pointer(reference.GetString()!) is not { } target)
            {
                return null;
            }

            node = target;
        }

        return node;
    }

    private JsonElement? Pointer(string pointer)
    {
        if (pointer == "#")
        {
            return schema;
        }

        if (!pointer.StartsWith("#/", StringComparison.Ordinal))
        {
            return null;
        }

        var node = schema;
        foreach (var token in pointer[2..].Split('/'))
        {
            var name = token.Replace("~1", "/", StringComparison.Ordinal).Replace("~0", "~", StringComparison.Ordinal);
            if (node.ValueKind == JsonValueKind.Object && node.TryGetProperty(name, out var child))
            {
                node = child;
            }
            else if (node.ValueKind == JsonValueKind.Array
                && int.TryParse(name, System.Globalization.CultureInfo.InvariantCulture, out var index)
                && index >= 0
                && index < node.GetArrayLength())
            {
                node = node[index];
            }
            else
            {
                return null;
            }
        }

        return node;
    }

    private static bool IsNavigable(JsonElement node) => KindOf(node) == FieldKind.Object;

    private static JsonProperty? FindProperty(JsonElement parent, string name)
    {
        JsonProperty? found = null;
        foreach (var property in parent.GetProperty("properties").EnumerateObject())
        {
            if (property.NameEquals(name))
            {
                return property;
            }

            if (found is null && string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                found = property;
            }
        }

        return found;
    }

    private static bool IsRequired(JsonElement parent, string name) =>
        parent.TryGetProperty("required", out var required)
        && required.ValueKind == JsonValueKind.Array
        && required.EnumerateArray().Any(item => item.ValueKind == JsonValueKind.String && item.ValueEquals(name));

    private static bool IsNullable(JsonElement node) =>
        node.ValueKind == JsonValueKind.Object
        && node.TryGetProperty("type", out var type)
        && type.ValueKind == JsonValueKind.Array
        && type.EnumerateArray().Any(item => item.ValueKind == JsonValueKind.String && item.ValueEquals("null"));

    private static FieldKind KindOf(JsonElement node)
    {
        if (node.ValueKind != JsonValueKind.Object || TypeOf(node) is not { } type)
        {
            return FieldKind.Unsupported;
        }

        return type switch
        {
            "string" when node.TryGetProperty("enum", out var values) && values.ValueKind == JsonValueKind.Array =>
                FieldKind.Enum,
            "string" => FormatOf(node) switch
            {
                "date" => FieldKind.Date,
                "date-time" => FieldKind.DateTime,
                _ => FieldKind.String,
            },
            "integer" or "number" => FieldKind.Number,
            "boolean" => FieldKind.Boolean,
            "object" when node.TryGetProperty("properties", out var properties)
                && properties.ValueKind == JsonValueKind.Object => FieldKind.Object,
            "array" => FieldKind.Array,
            _ => FieldKind.Unsupported,
        };
    }

    /// <summary>The one type name besides <c>null</c>; null when there is none or more than one.</summary>
    private static string? TypeOf(JsonElement node)
    {
        if (!node.TryGetProperty("type", out var type))
        {
            return null;
        }

        if (type.ValueKind == JsonValueKind.String)
        {
            return type.GetString();
        }

        if (type.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        string[] names =
        [
            .. type.EnumerateArray()
                .Where(item => item.ValueKind == JsonValueKind.String && !item.ValueEquals("null"))
                .Select(item => item.GetString()!),
        ];
        return names.Length == 1 ? names[0] : null;
    }

    private static string? FormatOf(JsonElement node) =>
        node.TryGetProperty("format", out var format) && format.ValueKind == JsonValueKind.String
            ? format.GetString()
            : null;

    private static string[] EnumValuesOf(JsonElement node) =>
    [
        .. node.GetProperty("enum").EnumerateArray()
            .Where(item => item.ValueKind == JsonValueKind.String)
            .Select(item => item.GetString()!),
    ];
}
