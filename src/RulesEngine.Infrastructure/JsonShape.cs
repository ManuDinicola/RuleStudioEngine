using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace RulesEngine.Infrastructure;

/// <summary>
/// Compares a JSON document with the shape of a type and collects every mismatch. System.Text.Json alone stops at
/// the first one.
/// </summary>
internal static class JsonShape
{
    private const string NotAnObject = "must be a JSON object";
    private const string WrongType = "has the wrong type";
    private const string Null = "must not be null";

    /// <summary>
    /// Deserializes <paramref name="element"/> into <paramref name="type"/>. Returns null, and at least one error,
    /// when the document does not fit.
    /// </summary>
    public static object? Deserialize(
        JsonElement element, Type type, JsonSerializerOptions options, List<JsonShapeError> errors)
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
        catch (JsonException)
        {
            // The exception text and path can quote the document, so neither is passed on.
            errors.Add(new JsonShapeError("", "could not be read"));
            return null;
        }
    }

    private static void Walk(JsonElement element, JsonTypeInfo typeInfo, string path, List<JsonShapeError> errors)
    {
        switch (typeInfo.Kind)
        {
            case JsonTypeInfoKind.Object:
                WalkObject(element, typeInfo, path, errors);
                break;

            case JsonTypeInfoKind.Enumerable:
                WalkArray(element, typeInfo, path, errors);
                break;

            default:
                CheckValue(element, typeInfo, path, errors);
                break;
        }
    }

    private static void WalkObject(
        JsonElement element, JsonTypeInfo typeInfo, string path, List<JsonShapeError> errors)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            errors.Add(new JsonShapeError(path, NotAnObject));
            return;
        }

        foreach (var property in typeInfo.Properties)
        {
            // Computed and ignored members are never read from JSON.
            if (property.Set is null && property.AssociatedParameter is null)
            {
                continue;
            }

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
                    errors.Add(new JsonShapeError(propertyPath, "is required"));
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
            else
            {
                Walk(matches[0], typeInfo.Options.GetTypeInfo(property.PropertyType), propertyPath, errors);
            }
        }

        ReportUnknownMembers(element, typeInfo, path, errors);
    }

    private static void ReportUnknownMembers(
        JsonElement element, JsonTypeInfo typeInfo, string path, List<JsonShapeError> errors)
    {
        if (typeInfo.Options.UnmappedMemberHandling != JsonUnmappedMemberHandling.Disallow)
        {
            return;
        }

        errors.AddRange(element.EnumerateObject()
            .Where(member => !typeInfo.Properties.Any(
                property => string.Equals(member.Name, property.Name, StringComparison.OrdinalIgnoreCase)))
            .Select(member => new JsonShapeError(Combine(path, member.Name), "is not a known field")));
    }

    private static void WalkArray(
        JsonElement element, JsonTypeInfo typeInfo, string path, List<JsonShapeError> errors)
    {
        if (element.ValueKind != JsonValueKind.Array)
        {
            errors.Add(new JsonShapeError(path, WrongType));
            return;
        }

        var elementType = typeInfo.ElementType!;
        var allowsNull = Nullable.GetUnderlyingType(elementType) is not null;
        var elementInfo = typeInfo.Options.GetTypeInfo(elementType);

        var index = 0;
        foreach (var item in element.EnumerateArray())
        {
            var itemPath = string.Create(CultureInfo.InvariantCulture, $"{path}[{index++}]");
            if (item.ValueKind != JsonValueKind.Null)
            {
                Walk(item, elementInfo, itemPath, errors);
            }
            else if (!allowsNull)
            {
                errors.Add(new JsonShapeError(itemPath, Null));
            }
        }
    }

    private static string Combine(string path, string name) => path.Length == 0 ? name : $"{path}.{name}";

    private static void CheckValue(
        JsonElement element, JsonTypeInfo typeInfo, string path, List<JsonShapeError> errors)
    {
        try
        {
            element.Deserialize(typeInfo);
        }
        catch (Exception exception)
            when (exception is JsonException or NotSupportedException or FormatException or InvalidOperationException)
        {
            errors.Add(new JsonShapeError(path, WrongType));
        }
    }
}
