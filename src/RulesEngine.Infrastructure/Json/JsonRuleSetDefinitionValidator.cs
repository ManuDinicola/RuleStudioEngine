using System.Text.Json;
using RulesEngine.Application.Contexts;
using RulesEngine.Application.Ports.Driven;
using RulesEngine.Application.Ports.Driving;
using RulesEngine.Application.Validation;
using RulesEngine.Domain;

namespace RulesEngine.Infrastructure.Json;

/// <summary>The checks of a rule-set definition, shared by file loading and the validate endpoint.</summary>
public sealed class JsonRuleSetDefinitionValidator(
    IExpressionReader reader, ExpressionValidator validator, IContextSchemaRegistry schemas)
    : IRuleSetDefinitionValidator
{
    /// <inheritdoc />
    public IReadOnlyList<ValidationError> Validate(JsonElement definition, ExpressionLimits limits)
    {
        var errors = new List<ValidationError>();
        if (RuleSetDocumentReader.Read(definition, reader, errors) is { } document)
        {
            ValidateContent(document, limits, errors);
        }

        return errors;
    }

    /// <summary>
    /// Looks up the context schema of a document that was read and validates its expression against it, adding to
    /// <paramref name="errors"/>. Returns the tree when it can be built.
    /// </summary>
    internal Node? ValidateContent(RuleSetDocument document, ExpressionLimits limits, List<ValidationError> errors)
    {
        ContextSchemaDescriptor? schema = null;
        if (document.ContextSchema is { } schemaId && !schemas.TryGet(schemaId, out schema))
        {
            errors.Add(ContextSchemaErrors.Unknown(schemaId));
        }

        if (document.Expression is not { } expression)
        {
            return null;
        }

        var validation = validator.Validate(expression, schema, limits);
        if (validation.IsOverNodeLimit)
        {
            // Only the limit is reported, so the errors found while reading the expression are dropped.
            errors.RemoveAll(error => error.Location.StartsWith("expression", StringComparison.Ordinal));
        }

        errors.AddRange(validation.Errors);
        return validation.Root;
    }
}
