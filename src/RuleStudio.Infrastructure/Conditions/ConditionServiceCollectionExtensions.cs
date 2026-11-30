using Microsoft.Extensions.DependencyInjection;
using RuleStudio.Application.Conditions;
using RuleStudio.Application.Ports;

namespace RuleStudio.Infrastructure.Conditions;

/// <summary>Registers conditions.</summary>
public static class ConditionServiceCollectionExtensions
{
    /// <summary>
    /// Adds <see cref="ConditionService"/> and its store, scoped over the request's database context. The audit writer
    /// and the clock come with <c>AddRuleSets</c>.
    /// </summary>
    public static IServiceCollection AddConditions(this IServiceCollection services)
    {
        services.AddScoped<IConditionStore, ConditionStore>();
        services.AddScoped<ConditionService>();
        return services;
    }
}
