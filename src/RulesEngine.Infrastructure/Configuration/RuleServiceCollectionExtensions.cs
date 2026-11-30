using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using RulesEngine.Application.Ports.Driven;
using RulesEngine.Infrastructure.Json;
using RulesEngine.Infrastructure.Registry;

namespace RulesEngine.Infrastructure.Configuration;

/// <summary>Registers rules in the container.</summary>
public static class RuleServiceCollectionExtensions
{
    /// <summary>
    /// Registers every rule of <paramref name="assembly"/> as a singleton, with the rule and context schema registries
    /// and the binders.
    /// </summary>
    /// <exception cref="RuleRegistrationException">A rule or context schema is invalid or an id is duplicated.</exception>
    public static IServiceCollection AddRules(this IServiceCollection services, Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        return services.AddRules(assembly.GetTypes());
    }

    /// <summary>
    /// Registers every rule and context schema among <paramref name="candidateTypes"/>; other types are ignored.
    /// </summary>
    /// <exception cref="RuleRegistrationException">A rule or context schema is invalid or an id is duplicated.</exception>
    public static IServiceCollection AddRules(this IServiceCollection services, IEnumerable<Type> candidateTypes)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(candidateTypes);

        var (rules, contextSchemas) = RuleScanner.Scan(candidateTypes);
        foreach (var rule in rules)
        {
            services.TryAddSingleton(rule.RuleType);
        }

        services.AddSingleton<IRuleRegistry>(provider => new RuleRegistry(rules, provider));
        services.AddSingleton<IContextSchemaRegistry>(new ContextSchemaRegistry(contextSchemas));
        services.TryAddSingleton<IContextBinder, JsonContextBinder>();
        services.TryAddSingleton<IParameterBinder, JsonParameterBinder>();
        return services;
    }
}
