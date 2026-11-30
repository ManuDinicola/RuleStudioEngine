using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using Microsoft.Extensions.DependencyInjection;
using RulesEngine.Application.Evaluation;
using RulesEngine.Application.Ports.Driven;
using RulesEngine.Application.Rules;
using RulesEngine.Domain;

namespace RulesEngine.Infrastructure.Registry;

/// <summary>Holds one compiled invoker per rule. Resolves every rule when constructed.</summary>
internal sealed class RuleRegistry : IRuleRegistry
{
    private readonly FrozenDictionary<string, RuleDescriptor> _byId;

    public RuleRegistry(IReadOnlyList<ScannedRule> rules, IServiceProvider services)
    {
        RuleDescriptor[] descriptors =
        [
            .. rules
                .OrderBy(rule => rule.Attribute.Id, StringComparer.Ordinal)
                .Select(rule => Describe(rule, services.GetRequiredService(rule.RuleType))),
        ];

        Rules = Array.AsReadOnly(descriptors);
        _byId = descriptors.ToFrozenDictionary(rule => rule.Id, StringComparer.Ordinal);
    }

    public IReadOnlyList<RuleDescriptor> Rules { get; }

    public bool TryGet(string id, [NotNullWhen(true)] out RuleDescriptor? rule) => _byId.TryGetValue(id, out rule);

    private static RuleDescriptor Describe(ScannedRule rule, object instance) =>
        new(
            rule.Attribute.Id,
            rule.Attribute.Description,
            rule.RuleType,
            rule.InputType,
            rule.ParametersType,
            Compile(rule, instance),
            string.IsNullOrWhiteSpace(rule.Attribute.DisplayName) ? rule.Attribute.Id : rule.Attribute.DisplayName,
            rule.Attribute.Deprecated,
            rule.ContextSchemaId);

    private static RuleInvocation Compile(ScannedRule rule, object instance)
    {
        var input = Expression.Parameter(typeof(object), "input");
        var parameters = Expression.Parameter(typeof(object), "parameters");
        var ct = Expression.Parameter(typeof(CancellationToken), "ct");

        var call = Expression.Call(
            Expression.Constant(instance, rule.Contract),
            rule.Contract.GetMethod(nameof(IRule<object, object>.EvaluateAsync))!,
            Expression.Convert(input, rule.InputType),
            Expression.Convert(parameters, rule.ParametersType),
            ct);

        return Expression.Lambda<RuleInvocation>(call, input, parameters, ct).Compile();
    }
}
