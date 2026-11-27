using System.Text.Json;
using RulesEngine.Application;
using RulesEngine.Domain;

namespace RulesEngine.Infrastructure;

/// <summary>The checks of a rule-set definition, shared by file loading and the validate endpoint.</summary>
public sealed class JsonRuleSetDefinitionValidator(IExpressionReader reader, ExpressionValidator validator)
    : IRuleSetDefinitionValidator
{
    /// <inheritdoc />
    public IReadOnlyList<ValidationError> Validate(JsonElement definition, ExpressionLimits limits)
    {
        var errors = new List<ValidationError>();
        if (RuleSetDocumentReader.Read(definition, reader, errors) is { } document)
        {
            ValidateExpression(document, limits, errors);
        }

        return errors;
    }

    /// <summary>
    /// Validates the expression of a document that was read, adding to <paramref name="errors"/>. Returns the tree
    /// when it can be built.
    /// </summary>
    internal Node? ValidateExpression(RuleSetDocument document, ExpressionLimits limits, List<ValidationError> errors)
    {
        if (document.Expression is not { } expression)
        {
            return null;
        }

        var validation = validator.Validate(expression, limits);
        if (validation.IsOverNodeLimit)
        {
            // Only the limit is reported, so the errors found while reading the expression are dropped.
            errors.RemoveAll(error => error.Location.StartsWith("expression", StringComparison.Ordinal));
        }

        errors.AddRange(validation.Errors);
        return validation.Root;
    }
}
