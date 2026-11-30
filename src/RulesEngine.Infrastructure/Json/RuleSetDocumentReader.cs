using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Unicode;
using RulesEngine.Application.Contexts;
using RulesEngine.Application.Definitions;
using RulesEngine.Application.Ports.Driven;
using RulesEngine.Application.Validation;
using RulesEngine.Domain;

namespace RulesEngine.Infrastructure.Json;

/// <summary>Reads one rule-set file.</summary>
internal static class RuleSetDocumentReader
{
    // A node takes two JSON levels, so this covers the largest allowed MaxDepth with room to report beyond it.
    private static readonly JsonDocumentOptions ParserOptions = new() { MaxDepth = 256 };

    /// <summary>Returns null, with an error, when the content cannot be read at all.</summary>
    public static RuleSetDocument? Read(
        ReadOnlyMemory<byte> utf8, IExpressionReader reader, List<ValidationError> errors)
    {
        if (utf8.Span.StartsWith(Encoding.UTF8.Preamble))
        {
            utf8 = utf8[Encoding.UTF8.Preamble.Length..];
        }

        if (!Utf8.IsValid(utf8.Span))
        {
            errors.Add(new ValidationError("", "is not valid UTF-8"));
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(utf8, ParserOptions);
            return Read(document.RootElement, reader, errors);
        }
        catch (JsonException exception)
        {
            errors.Add(new ValidationError("", string.Create(
                CultureInfo.InvariantCulture,
                $"is not valid JSON (line {exception.LineNumber + 1}, position {exception.BytePositionInLine + 1})")));
            return null;
        }
    }

    /// <summary>Reads a parsed definition. Returns null, with an error, when it cannot be read at all.</summary>
    public static RuleSetDocument? Read(JsonElement root, IExpressionReader reader, List<ValidationError> errors)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            errors.Add(new ValidationError("", "must be a JSON object"));
            return null;
        }

        var errorCount = errors.Count;
        try
        {
            return ReadRoot(root, reader, errors);
        }
        catch (InvalidOperationException)
        {
            // Raised when a string is decoded, for example an unpaired surrogate escape.
            errors.RemoveRange(errorCount, errors.Count - errorCount);
            errors.Add(new ValidationError("", "contains a string that cannot be read"));
            return null;
        }
    }

    private static RuleSetDocument ReadRoot(
        JsonElement root, IExpressionReader reader, List<ValidationError> errors)
    {
        var members = JsonMembers.Read(root, "", errors);
        JsonMembers.ReportUnknown(
            members, "", errors, "id", "version", "description", "evaluationMode", "contextSchema", "expression");

        var id = ReadRequiredString(members, "id", errors);
        var version = ReadVersion(members, errors);
        var description = ReadDescription(members, errors);
        var mode = ReadMode(members, errors);
        var contextSchema = ReadRequiredString(members, ContextSchemaErrors.Location, errors);

        NodeDefinition? expression = null;
        if (members.TryGetValue("expression", out var value))
        {
            var read = reader.Read(value, "expression");
            errors.AddRange(read.Errors);
            expression = read.Root;
        }
        else
        {
            errors.Add(new ValidationError("expression", "is required"));
        }

        return new RuleSetDocument(id, version, description, mode, contextSchema, expression, root.Clone());
    }

    private static string? ReadRequiredString(
        Dictionary<string, JsonElement> members, string name, List<ValidationError> errors)
    {
        if (!members.TryGetValue(name, out var value))
        {
            errors.Add(new ValidationError(name, "is required"));
            return null;
        }

        if (value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(value.GetString()))
        {
            return value.GetString();
        }

        errors.Add(new ValidationError(name, "must be a non-empty string"));
        return null;
    }

    private static int? ReadVersion(Dictionary<string, JsonElement> members, List<ValidationError> errors)
    {
        if (!members.TryGetValue("version", out var value))
        {
            errors.Add(new ValidationError("version", "is required"));
            return null;
        }

        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var version) && version >= 1)
        {
            return version;
        }

        errors.Add(new ValidationError("version", "must be a whole number of at least 1"));
        return null;
    }

    private static string? ReadDescription(Dictionary<string, JsonElement> members, List<ValidationError> errors)
    {
        if (!members.TryGetValue("description", out var value))
        {
            return null;
        }

        if (value.ValueKind is JsonValueKind.String or JsonValueKind.Null)
        {
            return value.GetString();
        }

        errors.Add(new ValidationError("description", "must be a string"));
        return null;
    }

    private static EvaluationMode ReadMode(Dictionary<string, JsonElement> members, List<ValidationError> errors)
    {
        if (!members.TryGetValue("evaluationMode", out var value))
        {
            return EvaluationMode.ShortCircuit;
        }

        switch (value.ValueKind == JsonValueKind.String ? value.GetString() : null)
        {
            case nameof(EvaluationMode.ShortCircuit):
                return EvaluationMode.ShortCircuit;
            case nameof(EvaluationMode.Full):
                return EvaluationMode.Full;
            default:
                errors.Add(new ValidationError("evaluationMode", "must be 'ShortCircuit' or 'Full'"));
                return EvaluationMode.ShortCircuit;
        }
    }
}
