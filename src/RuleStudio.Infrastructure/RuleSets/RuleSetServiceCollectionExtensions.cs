using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using RuleStudio.Application.Audit;
using RuleStudio.Application.Engine;
using RuleStudio.Application.Ports;
using RuleStudio.Application.RuleSets;
using RuleStudio.Infrastructure.Audit;

namespace RuleStudio.Infrastructure.RuleSets;

/// <summary>Registers rule sets and what they need.</summary>
public static class RuleSetServiceCollectionExtensions
{
    /// <summary>
    /// Adds <see cref="RuleSetService"/>, its store, <see cref="IAuditWriter"/> and <see cref="ICodeRuleUsage"/>, all
    /// scoped over the request's database context. The host also provides the context, the current user and the engine
    /// client.
    /// </summary>
    public static IServiceCollection AddRuleSets(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<IAuditWriter, AuditWriter>();
        services.AddScoped<IRuleSetStore, RuleSetStore>();
        services.AddScoped<RuleSetService>();
        services.AddScoped<ICodeRuleUsage, CodeRuleUsage>();
        return services;
    }
}
