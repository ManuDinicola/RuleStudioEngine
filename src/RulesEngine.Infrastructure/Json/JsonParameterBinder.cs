using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using RulesEngine.Application.Ports.Driven;
using RulesEngine.Application.Rules;
using RulesEngine.Domain;

namespace RulesEngine.Infrastructure.Json;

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
            ? ValidateObject(value, element, typeInfo)
            : ValidateReadableProperties(element, typeInfo, shapeErrors));

        return errors.Count == 0 ? Success(value!) : Failure(errors);
    }

    private List<string> ValidateObject(object value, JsonElement element, JsonTypeInfo typeInfo)
    {
        var results = new List<ValidationResult>();
        try
        {
            Validator.TryValidateObject(value, new ValidationContext(value), results, validateAllProperties: true);
        }
        catch (Exception)
        {
            // A validator is the rule author's code and may throw, for example [MinLength] on a number.
            // Check the properties one at a time to name the one at fault.
            var errors = ValidateReadableProperties(element, typeInfo, []);
            return errors.Count > 0 ? errors : ["the parameters could not be validated"];
        }

        return
        [
            .. results.Select(result => Format(
                JsonNameOf(typeInfo, result.MemberNames.FirstOrDefault()), result.ErrorMessage!)),
        ];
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

            errors.AddRange(clrMember.GetCustomAttributes<ValidationAttribute>()
                .SelectMany(attribute => ValidateValue(attribute, member.Value, typeInfo, property, clrMember.Name)));
        }

        return errors;
    }

    private IEnumerable<string> ValidateValue(
        ValidationAttribute attribute,
        JsonElement value,
        JsonTypeInfo declaring,
        JsonPropertyInfo property,
        string clrName)
    {
        var results = new List<ValidationResult>();
        try
        {
            Validator.TryValidateValue(
                _shape.ReadMember(value, declaring, property),
                new ValidationContext(new object()) { MemberName = clrName, DisplayName = clrName },
                results,
                [attribute]);
        }
        catch (Exception)
        {
            return [Format(property.Name, $"{attribute.GetType().Name} cannot validate this value")];
        }

        return results.Select(result => Format(property.Name, result.ErrorMessage!));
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
