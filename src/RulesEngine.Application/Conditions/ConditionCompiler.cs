using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using RulesEngine.Application.Contexts;
using RulesEngine.Application.Definitions;
using RulesEngine.Application.Ports.Driven;
using RulesEngine.Application.Validation;
using RulesEngine.Domain;

namespace RulesEngine.Application.Conditions;

/// <summary>Validates condition nodes against a context schema and compiles them. Thread-safe.</summary>
/// <param name="schemas">Exports the context schemas.</param>
internal sealed partial class ConditionCompiler(IRuleSchemaProvider schemas)
{
    /// <summary>The most clauses a condition may have.</summary>
    public const int MaxClauses = 20;

    private readonly ConcurrentDictionary<ContextSchemaDescriptor, ContextFields> _fields = new();

    /// <summary>
    /// Reports every problem of <paramref name="definition"/> into <paramref name="errors"/>. Returns null when there
    /// is one, when the reader reported one, or when <paramref name="schema"/> is null: a condition is never built
    /// without the field checks.
    /// </summary>
    public ConditionNode? Compile(
        ConditionDefinition definition, int order, ContextSchemaDescriptor? schema, List<ValidationError> errors)
    {
        var firstError = errors.Count;
        var location = $"{definition.Location}.condition";

        if (definition.ConditionId is { } id && !Slug().IsMatch(id))
        {
            errors.Add(Error(
                definition,
                $"{location}.id",
                $"'{id}' is not a valid condition id: use lower-case letters and digits, separated by '.' or '-'"));
        }

        if (definition.Version is < 1)
        {
            errors.Add(Error(definition, $"{location}.version", "must be 1 or more"));
        }

        if (definition.Match is { } match and not ("all" or "any"))
        {
            errors.Add(Error(definition, $"{location}.match", "must be 'all' or 'any'"));
        }

        var clauses = CompileClauses(definition, location, schema, errors);

        return errors.Count == firstError
            && schema is not null
            && clauses is not null
            && definition is { ConditionId: { } conditionId, Version: { } version, Match: { } matchName }
                ? new ConditionNode(order, conditionId, version, new ContextCondition(matchName == "all", clauses))
                : null;
    }

    private List<ConditionClause>? CompileClauses(
        ConditionDefinition definition, string location, ContextSchemaDescriptor? schema, List<ValidationError> errors)
    {
        if (definition.Clauses is not { } clauses)
        {
            return null;
        }

        if (clauses.Count is 0 or > MaxClauses)
        {
            // The clauses are not checked, so that a huge list cannot produce thousands of errors.
            errors.Add(Error(
                definition,
                $"{location}.clauses",
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"a condition needs 1 to {MaxClauses} clauses but has {clauses.Count}")));
            return null;
        }

        if (schema is null)
        {
            // The caller reports the schema; the fields cannot be checked without it.
            return null;
        }

        var fields = _fields.GetOrAdd(schema, Export);
        var compiled = new List<ConditionClause>(clauses.Count);
        foreach (var clause in clauses)
        {
            if (CompileClause(definition, clause, schema, fields, errors) is { } built)
            {
                compiled.Add(built);
            }
        }

        return compiled.Count == clauses.Count ? compiled : null;
    }

    private static ConditionClause? CompileClause(
        ConditionDefinition definition,
        ClauseDefinition clause,
        ContextSchemaDescriptor schema,
        ContextFields fields,
        List<ValidationError> errors)
    {
        if (clause.Field is not { } path)
        {
            return null;
        }

        var target = fields.Find(path);
        if (FieldProblem(path, target, schema) is { } problem)
        {
            errors.Add(Error(
                definition, $"{clause.Location}.field", problem, ValidationCodes.ConditionFieldUnknown));
            return null;
        }

        if (clause.Operator is not { } op)
        {
            return null;
        }

        var field = target!;
        string[] allowed =
            [.. ClauseCompiler.OperatorsOf(field.Kind), .. field.MayBeMissing ? ClauseCompiler.NullChecks : []];
        if (!allowed.Contains(op, StringComparer.Ordinal))
        {
            errors.Add(Error(
                definition,
                $"{clause.Location}.operator",
                $"'{op}' cannot be used on '{path}' ({NameOf(field.Kind)}); use one of {string.Join(", ", allowed)}",
                ValidationCodes.ConditionOperatorInvalid));
            return null;
        }

        try
        {
            return ClauseCompiler.Compile(path, field, op, clause.Value, message => errors.Add(Error(
                definition, $"{clause.Location}.value", message, ValidationCodes.ConditionValueInvalid)));
        }
        catch (InvalidOperationException)
        {
            // Raised when a string is decoded, for example an unpaired surrogate escape.
            errors.Add(Error(
                definition,
                $"{clause.Location}.value",
                "contains a string that cannot be read",
                ValidationCodes.ConditionValueInvalid));
            return null;
        }
    }

    /// <summary>Why the path is not a field a condition can use; null when it is one.</summary>
    private static string? FieldProblem(string path, ContextField? field, ContextSchemaDescriptor schema) =>
        field switch
        {
            null => $"'{path}' is not a field of context schema '{schema.Id}'",
            { Kind: FieldKind.Array } => $"'{path}' is an array; arrays cannot be used in a condition",
            { Kind: FieldKind.Unsupported } => $"'{path}' has a type that a condition cannot use",
            { Kind: FieldKind.Object, MayBeMissing: false } =>
                $"'{path}' is an object that is never null; use one of its fields",
            _ => null,
        };

    private static string NameOf(FieldKind kind) => kind switch
    {
        FieldKind.Number => "number",
        FieldKind.String => "string",
        FieldKind.Enum => "enum",
        FieldKind.Date => "date",
        FieldKind.DateTime => "date-time",
        FieldKind.Boolean => "boolean",
        _ => "object",
    };

    private ContextFields Export(ContextSchemaDescriptor schema) =>
        new(JsonElement.Parse(schemas.DescribeContext(schema).ToJsonString()));

    private static ValidationError Error(
        NodeDefinition node, string location, string message, string code = ValidationCodes.DefinitionInvalid) =>
        new(location, message) { Code = code, NodeId = node.Id };

    [GeneratedRegex(@"^[a-z0-9]+([.-][a-z0-9]+)*\z", RegexOptions.CultureInvariant)]
    private static partial Regex Slug();
}
