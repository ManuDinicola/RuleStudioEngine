using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace RulesEngine.Infrastructure.Json;

/// <summary>
/// Compares a JSON document with the shape of a type and collects every mismatch. System.Text.Json alone stops at
/// the first one. Thread-safe.
/// </summary>
internal sealed class JsonShape(JsonSerializerOptions options)
{
    private const string NotAnObject = "must be a JSON object";
    private const string WrongType = "has the wrong type";
    private const string Null = "must not be null";
    private const string Required = "is required";

    // Options that carry the serializer settings declared on one member.
    private readonly ConcurrentDictionary<JsonPropertyInfo, JsonSerializerOptions> _memberOptions = new();

    /// <summary>Whether JSON can set the member; computed and ignored members are never read.</summary>
    public static bool IsRead(JsonTypeInfo declaring, JsonPropertyInfo property) =>
        property.Set is not null
        || property.AssociatedParameter is not null
        || (property.ObjectCreationHandling ?? declaring.PreferredPropertyObjectCreationHandling)
            == JsonObjectCreationHandling.Populate;

    /// <summary>
    /// Deserializes <paramref name="element"/> into <paramref name="type"/>. Returns null, and at least one error,
    /// when the document does not fit.
    /// </summary>
    public object? Deserialize(JsonElement element, Type type, List<JsonShapeError> errors)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            errors.Add(new JsonShapeError("", NotAnObject));
            return null;
        }

        var errorCount = errors.Count;
        Walk(element, options.GetTypeInfo(type), "", errors);
        if (errors.Count > errorCount)
        {
            return null;
        }

        try
        {
            return element.Deserialize(type, options);
        }
        catch (Exception exception) when (IsBindingFailure(exception))
        {
            // The exception text and path can quote the document, so neither is passed on.
            errors.Add(new JsonShapeError("", "could not be read"));
            return null;
        }
    }

    /// <summary>Deserializes the value of one member, with the settings declared on it.</summary>
    public object? ReadMember(JsonElement value, JsonTypeInfo declaring, JsonPropertyInfo property) =>
        value.Deserialize(property.PropertyType, OptionsFor(declaring, property));

    private static bool IsBindingFailure(Exception exception) =>
        // ArgumentException covers an input type whose constructor or setter rejects a value.
        exception is JsonException or NotSupportedException or FormatException or InvalidOperationException
            or ArgumentException;

    private static string Combine(string path, string name) => path.Length == 0 ? name : $"{path}.{name}";

    private void Walk(JsonElement element, JsonTypeInfo typeInfo, string path, List<JsonShapeError> errors)
    {
        if (typeInfo.PolymorphismOptions is { } polymorphism)
        {
            WalkPolymorphic(element, typeInfo, polymorphism, path, errors);
            return;
        }

        switch (typeInfo.Kind)
        {
            case JsonTypeInfoKind.Object:
                WalkObject(element, typeInfo, path, errors);
                break;

            case JsonTypeInfoKind.Enumerable:
                WalkArray(element, typeInfo, path, errors);
                break;

            case JsonTypeInfoKind.Dictionary:
                WalkDictionary(element, typeInfo, path, errors);
                break;

            default:
                CheckValue(element, typeInfo.Type, options, path, errors);
                break;
        }
    }

    private void WalkPolymorphic(
        JsonElement element,
        JsonTypeInfo typeInfo,
        JsonPolymorphismOptions polymorphism,
        string path,
        List<JsonShapeError> errors)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            errors.Add(new JsonShapeError(path, NotAnObject));
            return;
        }

        var name = polymorphism.TypeDiscriminatorPropertyName;
        if (!element.TryGetProperty(name, out var discriminator))
        {
            if (typeInfo.Type.IsAbstract)
            {
                errors.Add(new JsonShapeError(Combine(path, name), Required));
            }
            else
            {
                WalkObject(element, typeInfo, path, errors);
            }

            return;
        }

        var derived = polymorphism.DerivedTypes
            .Where(candidate => Matches(discriminator, candidate.TypeDiscriminator))
            .Select(candidate => candidate.DerivedType)
            .FirstOrDefault();
        if (derived is null)
        {
            errors.Add(new JsonShapeError(Combine(path, name), "is not a recognised type"));
            return;
        }

        WalkObject(element, options.GetTypeInfo(derived), path, errors, name);
    }

    private static bool Matches(JsonElement discriminator, object? expected) => expected switch
    {
        string text => discriminator.ValueKind == JsonValueKind.String && discriminator.ValueEquals(text),
        int number => discriminator.ValueKind == JsonValueKind.Number
            && discriminator.TryGetInt32(out var actual)
            && actual == number,
        _ => false,
    };

    private void WalkObject(
        JsonElement element,
        JsonTypeInfo typeInfo,
        string path,
        List<JsonShapeError> errors,
        string? discriminatorName = null)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            errors.Add(new JsonShapeError(path, NotAnObject));
            return;
        }

        foreach (var property in typeInfo.Properties.Where(property => IsRead(typeInfo, property)))
        {
            JsonElement[] matches =
            [
                .. element.EnumerateObject()
                    .Where(member => string.Equals(member.Name, property.Name, StringComparison.OrdinalIgnoreCase))
                    .Select(member => member.Value),
            ];
            var propertyPath = Combine(path, property.Name);

            if (matches.Length == 0)
            {
                if (property.IsRequired)
                {
                    errors.Add(new JsonShapeError(propertyPath, Required));
                }
            }
            else if (matches.Length > 1)
            {
                errors.Add(new JsonShapeError(propertyPath, "appears more than once"));
            }
            else if (matches[0].ValueKind == JsonValueKind.Null)
            {
                if (!(property.AssociatedParameter?.IsNullable ?? property.IsSetNullable))
                {
                    errors.Add(new JsonShapeError(propertyPath, Null));
                }
            }
            else if (HasOwnSettings(typeInfo, property))
            {
                // Only the serializer knows which shapes these settings accept.
                CheckValue(matches[0], property.PropertyType, OptionsFor(typeInfo, property), propertyPath, errors);
            }
            else
            {
                Walk(matches[0], options.GetTypeInfo(property.PropertyType), propertyPath, errors);
            }
        }

        ReportUnknownMembers(element, typeInfo, path, errors, discriminatorName);
    }

    private bool HasOwnSettings(JsonTypeInfo declaring, JsonPropertyInfo property)
    {
        if (property.CustomConverter is not null)
        {
            return true;
        }

        if ((property.NumberHandling ?? declaring.NumberHandling) is null)
        {
            return false;
        }

        // Number handling concerns plain values and collections of them; nested objects are still walked.
        var info = options.GetTypeInfo(property.PropertyType);
        return info.Kind == JsonTypeInfoKind.None
            || (info.ElementType is { } element && options.GetTypeInfo(element).Kind == JsonTypeInfoKind.None);
    }

    private JsonSerializerOptions OptionsFor(JsonTypeInfo declaring, JsonPropertyInfo property)
    {
        var converter = property.CustomConverter;
        var numberHandling = property.NumberHandling ?? declaring.NumberHandling;
        if (converter is null && numberHandling is null)
        {
            return options;
        }

        return _memberOptions.GetOrAdd(property, _ =>
        {
            var memberOptions = new JsonSerializerOptions(options);
            memberOptions.NumberHandling = numberHandling ?? options.NumberHandling;
            if (converter is not null)
            {
                memberOptions.Converters.Insert(0, converter);
            }

            return memberOptions;
        });
    }

    private static void ReportUnknownMembers(
        JsonElement element,
        JsonTypeInfo typeInfo,
        string path,
        List<JsonShapeError> errors,
        string? discriminatorName)
    {
        if (typeInfo.Options.UnmappedMemberHandling != JsonUnmappedMemberHandling.Disallow)
        {
            return;
        }

        errors.AddRange(element.EnumerateObject()
            .Where(member => member.Name != discriminatorName && !typeInfo.Properties.Any(
                property => string.Equals(member.Name, property.Name, StringComparison.OrdinalIgnoreCase)))
            .Select(member => new JsonShapeError(Combine(path, member.Name), "is not a known field")));
    }

    private void WalkArray(JsonElement element, JsonTypeInfo typeInfo, string path, List<JsonShapeError> errors)
    {
        if (element.ValueKind != JsonValueKind.Array)
        {
            errors.Add(new JsonShapeError(path, WrongType));
            return;
        }

        var elementType = typeInfo.ElementType!;
        var index = 0;
        foreach (var item in element.EnumerateArray())
        {
            var itemPath = string.Create(CultureInfo.InvariantCulture, $"{path}[{index++}]");
            WalkItem(item, elementType, itemPath, errors);
        }
    }

    private void WalkDictionary(JsonElement element, JsonTypeInfo typeInfo, string path, List<JsonShapeError> errors)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            errors.Add(new JsonShapeError(path, NotAnObject));
            return;
        }

        var errorCount = errors.Count;
        foreach (var member in element.EnumerateObject())
        {
            // Keys are data from the document, so they never appear in a path.
            WalkItem(member.Value, typeInfo.ElementType!, Combine(path, "*"), errors);
        }

        if (errors.Count == errorCount)
        {
            // Catches keys that cannot be converted to the key type.
            CheckValue(element, typeInfo.Type, options, path, errors);
        }
    }

    private void WalkItem(JsonElement item, Type itemType, string path, List<JsonShapeError> errors)
    {
        if (item.ValueKind != JsonValueKind.Null)
        {
            Walk(item, options.GetTypeInfo(itemType), path, errors);
        }
        else if (Nullable.GetUnderlyingType(itemType) is null)
        {
            errors.Add(new JsonShapeError(path, Null));
        }
    }

    private static void CheckValue(
        JsonElement element, Type type, JsonSerializerOptions valueOptions, string path, List<JsonShapeError> errors)
    {
        try
        {
            if (HasCombinedEnumNames(element, type, valueOptions))
            {
                errors.Add(new JsonShapeError(path, WrongType));
                return;
            }

            element.Deserialize(type, valueOptions);
        }
        catch (Exception exception) when (IsBindingFailure(exception))
        {
            errors.Add(new JsonShapeError(path, WrongType));
        }
    }

    // The built-in enum converter reads "A,B" as the two values combined, even for an enum without [Flags], where the
    // result is another member or none at all. Looks inside collections, which can reach here as a whole.
    private static bool HasCombinedEnumNames(JsonElement element, Type type, JsonSerializerOptions valueOptions)
    {
        var valueType = Nullable.GetUnderlyingType(type) ?? type;
        if (valueType.IsEnum)
        {
            return element.ValueKind == JsonValueKind.String
                && IsCombinedName(element.GetString()!, valueType, valueOptions);
        }

        // A type read by a custom converter has no element type, so it is left to that converter.
        var info = valueOptions.GetTypeInfo(type);
        if (info.ElementType is not { } itemType)
        {
            return false;
        }

        return element.ValueKind switch
        {
            JsonValueKind.Array => element.EnumerateArray()
                .Any(item => HasCombinedEnumNames(item, itemType, valueOptions)),
            JsonValueKind.Object => element.EnumerateObject()
                .Any(member => (info.KeyType is { IsEnum: true } keyType
                        && IsCombinedName(member.Name, keyType, valueOptions))
                    || HasCombinedEnumNames(member.Value, itemType, valueOptions)),
            _ => false,
        };
    }

    private static bool IsCombinedName(string name, Type enumType, JsonSerializerOptions valueOptions) =>
        name.Contains(',', StringComparison.Ordinal)
        && !enumType.IsDefined(typeof(FlagsAttribute), inherit: false)
        // A converter written by a rule author may give the comma its own meaning.
        && valueOptions.GetTypeInfo(enumType).Converter.GetType().Assembly == typeof(JsonSerializer).Assembly;
}
