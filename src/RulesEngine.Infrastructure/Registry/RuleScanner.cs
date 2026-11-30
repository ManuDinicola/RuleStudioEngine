using System.Reflection;
using RulesEngine.Application.Contexts;
using RulesEngine.Domain;
using RulesEngine.Infrastructure.Json;

namespace RulesEngine.Infrastructure.Registry;

/// <summary>Finds rule classes and context schemas, and reports every invalid one.</summary>
internal static class RuleScanner
{
    public static (IReadOnlyList<ScannedRule> Rules, IReadOnlyList<ContextSchemaDescriptor> ContextSchemas) Scan(
        IEnumerable<Type> candidateTypes)
    {
        Type[] candidates = [.. candidateTypes];
        var rules = new List<ScannedRule>();
        var errors = new List<string>();

        foreach (var type in candidates.Where(type => type.IsClass).Distinct())
        {
            var attribute = type.GetCustomAttribute<RuleAttribute>(inherit: false);
            Type[] contracts = [.. type.GetInterfaces().Where(IsRuleContract)];

            // Not a rule at all, or an abstract base shared by rules.
            if (attribute is null && (contracts.Length == 0 || type.IsAbstract))
            {
                continue;
            }

            var problem = FindProblem(type, attribute, contracts)
                ?? FindBindingProblem(contracts[0])
                ?? FindContextSchemaProblem(contracts[0]);
            if (problem is null)
            {
                rules.Add(new ScannedRule(type, attribute!, contracts[0]));
            }
            else
            {
                errors.Add($"{type.FullName} {problem}");
            }
        }

        errors.AddRange(rules
            .GroupBy(rule => rule.Attribute.Id, StringComparer.Ordinal)
            .Where(group => group.Count() > 1)
            .Select(group => $"Rule id '{group.Key}' is used by more than one class: "
                + string.Join(", ", group.Select(rule => rule.RuleType.FullName))));

        // The input type of a rule is a context schema even when it is not among the candidates.
        var contextSchemas = ContextSchemaScanner.Scan(candidates.Concat(rules.Select(rule => rule.InputType)), errors);

        return errors.Count == 0 ? (rules, contextSchemas) : throw new RuleRegistrationException(errors);
    }

    private static string? FindProblem(Type type, RuleAttribute? attribute, Type[] contracts) =>
        (attribute, contracts.Length) switch
        {
            (null, _) => "implements IRule<,> but has no [Rule] attribute.",
            (_, 0) => "has a [Rule] attribute but does not implement IRule<,>.",
            (_, > 1) => "implements IRule<,> more than once.",
            _ when type.IsAbstract => "has a [Rule] attribute but is abstract.",
            _ when type.ContainsGenericParameters => "has a [Rule] attribute but is an open generic class.",
            _ when string.IsNullOrWhiteSpace(attribute.Id) => "has a blank rule id.",
            _ => null,
        };

    private static string? FindBindingProblem(Type contract)
    {
        var types = contract.GetGenericArguments();
        if (JsonContract.FindProblem(types[0], RulesJson.Context) is { } inputProblem)
        {
            return $"has an input type JSON cannot bind: {inputProblem}";
        }

        return types[1] != typeof(NoParameters)
            && JsonContract.FindProblem(types[1], RulesJson.Parameters) is { } parameterProblem
                ? $"has a parameter type JSON cannot bind: {parameterProblem}"
                : null;
    }

    private static string? FindContextSchemaProblem(Type contract)
    {
        var inputType = contract.GetGenericArguments()[0];
        return inputType.IsDefined(typeof(ContextSchemaAttribute), inherit: false)
            ? null
            : $"reads {inputType.FullName}, which has no [ContextSchema] attribute.";
    }

    private static bool IsRuleContract(Type type) =>
        type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IRule<,>);
}
