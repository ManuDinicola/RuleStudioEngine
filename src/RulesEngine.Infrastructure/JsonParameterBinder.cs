using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using RulesEngine.Application;
using RulesEngine.Domain;

namespace RulesEngine.Infrastructure;

/// <summary>Binds parameters with System.Text.Json and validates them with DataAnnotations.</summary>
public sealed class JsonParameterBinder : IParameterBinder
{
    private readonly JsonShape _shape = new(RulesJson.Parameters);

    /// <inheritdoc />
    public ParameterBinding Bind(RuleDescriptor rule, JsonElement? parameters)
    {
        ArgumentNullException.ThrowIfNull(rule);

        var absent = parameters is null
            || parameters.Value.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null;

        if (rule.ParametersType == typeof(NoParameters))
        {
            var empty = absent
                || (parameters!.Value.ValueKind == JsonValueKind.Object
                    && !parameters.Value.EnumerateObject().Any());
            return empty ? Success(new NoParameters()) : Failure(["the rule takes no parameters"]);
        }

        if (absent)
        {
            return Failure(["parameters are required"]);
        }

        var element = parameters!.Value;
        var shapeErrors = new List<JsonShapeError>();
        var value = _shape.Deserialize(element, rule.ParametersType, shapeErrors);
        var typeInfo = RulesJson.Parameters.GetTypeInfo(rule.ParametersType);

        List<string> errors = [.. shapeErrors.Distinct().Select(error => Format(error.Field, error.Message))];
        errors.AddRange(value is not null
            ? Validate(value, typeInfo)
            : ValidateReadableProperties(element, typeInfo, shapeErrors));

        return errors.Count == 0 ? Success(value!) : Failure(errors);
    }

    private static IEnumerable<string> Validate(object value, JsonTypeInfo typeInfo)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(value, new ValidationContext(value), results, validateAllProperties: true);

        return results.Select(result => Format(
            JsonNameOf(typeInfo, result.MemberNames.FirstOrDefault()), result.ErrorMessage!));
    }

    /// <summary>
    /// When no object could be built, still checks the attributes of every property that can be read, so that all
    /// errors are reported together.
    /// </summary>
    private List<string> ValidateReadableProperties(
        JsonElement element, JsonTypeInfo typeInfo, List<JsonShapeError> shapeErrors)
    {
        var errors = new List<string>();
        // An error on the document as a whole means no member can be trusted.
        if (element.ValueKind != JsonValueKind.Object || shapeErrors.Any(error => error.Field.Length == 0))
        {
            return errors;
        }

        foreach (var property in typeInfo.Properties)
        {
            var hasShapeError = shapeErrors.Any(error =>
                error.Field.Split('.', '[')[0].Equals(property.Name, StringComparison.Ordinal));
            var member = element.EnumerateObject().FirstOrDefault(candidate =>
                candidate.Name.Equals(property.Name, StringComparison.OrdinalIgnoreCase));

            if (hasShapeError
                || member.Value.ValueKind == JsonValueKind.Undefined
                || property.AttributeProvider is not MemberInfo clrMember)
            {
                continue;
            }

            var results = new List<ValidationResult>();
            Validator.TryValidateValue(
                _shape.ReadMember(member.Value, typeInfo, property),
                new ValidationContext(new object()) { MemberName = clrMember.Name, DisplayName = clrMember.Name },
                results,
                clrMember.GetCustomAttributes<ValidationAttribute>());
            errors.AddRange(results.Select(result => Format(property.Name, result.ErrorMessage!)));
        }

        return errors;
    }

    private static string JsonNameOf(JsonTypeInfo typeInfo, string? clrName) =>
        typeInfo.Properties
            .FirstOrDefault(property => property.AttributeProvider is MemberInfo member && member.Name == clrName)
            ?.Name ?? "";

    private static string Format(string field, string message) =>
        field.Length == 0 ? message : $"{field}: {message}";

    private static ParameterBinding Success(object value) => new(value, []);

    private static ParameterBinding Failure(IReadOnlyList<string> errors) => new(null, errors);
}
