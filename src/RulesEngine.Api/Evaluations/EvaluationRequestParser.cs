using System.Text.Json;
using RulesEngine.Application.Contexts;
using RulesEngine.Application.Evaluation;
using RulesEngine.Application.Validation;
using RulesEngine.Domain;

namespace RulesEngine.Api.Evaluations;

/// <summary>
/// Checks the shape of an evaluation request. Unknown fields are errors, so that a typo cannot silently change what
/// is evaluated. A null field counts as absent.
/// </summary>
internal static class EvaluationRequestParser
{
    public static ParsedEvaluationRequest Parse(JsonElement body)
    {
        var errors = new List<ValidationError>();
        try
        {
            return Parse(body, errors);
        }
        catch (InvalidOperationException)
        {
            // Raised when a string is decoded, for example an unpaired surrogate escape.
            return new ParsedEvaluationRequest(
                null, false, [new ValidationError("", "the body contains a string that cannot be read")]);
        }
    }

    private static ParsedEvaluationRequest Parse(JsonElement body, List<ValidationError> errors)
    {
        ReportUnknown(
            body, "", errors, "ruleSetId", "ruleSetVersion", "expression", "contextSchema", "context", "options");

        var id = Optional(body, "ruleSetId");
        var version = Optional(body, "ruleSetVersion");
        var expression = Optional(body, "expression");

        string? ruleSetId = null;
        if (id is { } idValue)
        {
            ruleSetId = idValue.ValueKind == JsonValueKind.String ? idValue.GetString() : null;
            if (string.IsNullOrWhiteSpace(ruleSetId))
            {
                errors.Add(new ValidationError("ruleSetId", "must be a non-empty string"));
            }
        }

        if (id is null == expression is null)
        {
            errors.Add(new ValidationError("", "exactly one of 'ruleSetId' or 'expression' is required"));
        }

        int? ruleSetVersion = null;
        if (version is { } versionValue)
        {
            if (versionValue.ValueKind == JsonValueKind.Number
                && versionValue.TryGetInt32(out var number)
                && number >= 1)
            {
                ruleSetVersion = number;
            }
            else
            {
                errors.Add(new ValidationError("ruleSetVersion", "must be a whole number of at least 1"));
            }

            if (id is null)
            {
                errors.Add(new ValidationError("ruleSetVersion", "is only allowed with 'ruleSetId'"));
            }
        }

        var contextSchema = ParseContextSchema(body, id is not null, expression is not null, errors);

        var (mode, includeTrace) = ParseOptions(body, errors);
        var context = body.TryGetProperty("context", out var value) ? value : default;

        return errors.Count > 0
            ? new ParsedEvaluationRequest(null, false, errors)
            : new ParsedEvaluationRequest(
                new EvaluationRequest(ruleSetId, ruleSetVersion, expression, context, mode)
                {
                    ContextSchema = contextSchema,
                },
                includeTrace,
                []);
    }

    // An inline expression must say what it is written against; a rule set already does.
    private static string? ParseContextSchema(
        JsonElement body, bool hasRuleSetId, bool hasExpression, List<ValidationError> errors)
    {
        const string name = ContextSchemaErrors.Location;
        if (Optional(body, name) is not { } value)
        {
            if (hasExpression && !hasRuleSetId)
            {
                errors.Add(new ValidationError(name, "is required with 'expression'"));
            }

            return null;
        }

        var contextSchema = value.ValueKind == JsonValueKind.String ? value.GetString() : null;
        if (string.IsNullOrWhiteSpace(contextSchema))
        {
            errors.Add(new ValidationError(name, "must be a non-empty string"));
        }

        if (hasRuleSetId || !hasExpression)
        {
            errors.Add(new ValidationError(name, "is only allowed with 'expression'"));
        }

        return contextSchema;
    }

    private static (EvaluationMode? Mode, bool IncludeTrace) ParseOptions(
        JsonElement body, List<ValidationError> errors)
    {
        if (Optional(body, "options") is not { } options)
        {
            return (null, false);
        }

        if (options.ValueKind != JsonValueKind.Object)
        {
            errors.Add(new ValidationError("options", "must be a JSON object"));
            return (null, false);
        }

        ReportUnknown(options, "options.", errors, "evaluationMode", "includeTrace");

        EvaluationMode? mode = null;
        if (Optional(options, "evaluationMode") is { } modeValue)
        {
            mode = (modeValue.ValueKind == JsonValueKind.String ? modeValue.GetString() : null) switch
            {
                nameof(EvaluationMode.ShortCircuit) => EvaluationMode.ShortCircuit,
                nameof(EvaluationMode.Full) => EvaluationMode.Full,
                _ => null,
            };
            if (mode is null)
            {
                errors.Add(new ValidationError("options.evaluationMode", "must be 'ShortCircuit' or 'Full'"));
            }
        }

        var includeTrace = false;
        if (Optional(options, "includeTrace") is { } traceValue)
        {
            if (traceValue.ValueKind is JsonValueKind.True or JsonValueKind.False)
            {
                includeTrace = traceValue.GetBoolean();
            }
            else
            {
                errors.Add(new ValidationError("options.includeTrace", "must be true or false"));
            }
        }

        return (mode, includeTrace);
    }

    private static JsonElement? Optional(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind != JsonValueKind.Null ? value : null;

    private static void ReportUnknown(
        JsonElement element, string prefix, List<ValidationError> errors, params string[] known) =>
        errors.AddRange(element.EnumerateObject()
            .Where(property => !known.Contains(property.Name, StringComparer.Ordinal))
            .Select(property => new ValidationError(prefix + property.Name, "is not a known field")));
}
