using System.Reflection;
using RulesEngine.Application.Contexts;
using RulesEngine.Domain;
using RulesEngine.Infrastructure.Json;

namespace RulesEngine.Infrastructure.Registry;

/// <summary>Finds the types marked with <c>[ContextSchema]</c> and reports every invalid one.</summary>
internal static class ContextSchemaScanner
{
    public static IReadOnlyList<ContextSchemaDescriptor> Scan(IEnumerable<Type> candidateTypes, List<string> errors)
    {
        var schemas = new List<ContextSchemaDescriptor>();

        foreach (var type in candidateTypes.Distinct())
        {
            if (type.GetCustomAttribute<ContextSchemaAttribute>(inherit: false) is not { } attribute)
            {
                continue;
            }

            if (FindProblem(type, attribute) is { } problem)
            {
                errors.Add($"{type.FullName} {problem}");
            }
            else
            {
                schemas.Add(new ContextSchemaDescriptor(attribute.Id, attribute.Name, type));
            }
        }

        errors.AddRange(schemas
            .GroupBy(schema => schema.Id, StringComparer.Ordinal)
            .Where(group => group.Count() > 1)
            .Select(group => $"Context schema id '{group.Key}' is used by more than one type: "
                + string.Join(", ", group.Select(schema => schema.ClrType.FullName))));

        return schemas;
    }

    private static string? FindProblem(Type type, ContextSchemaAttribute attribute)
    {
        if (string.IsNullOrWhiteSpace(attribute.Id))
        {
            return "has a blank context schema id.";
        }

        if (string.IsNullOrWhiteSpace(attribute.Name))
        {
            return "has a blank context schema name.";
        }

        // A schema may have no rule, so its type is checked here too.
        return JsonContract.FindProblem(type, RulesJson.Context) is { } problem
            ? $"has [ContextSchema] but JSON cannot bind it: {problem}"
            : null;
    }
}
