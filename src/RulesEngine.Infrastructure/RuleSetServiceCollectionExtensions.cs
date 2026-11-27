using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using RulesEngine.Application;
using RulesEngine.Domain;

namespace RulesEngine.Infrastructure;

/// <summary>Registers rule-set settings and loading.</summary>
public static class RuleSetServiceCollectionExtensions
{
    /// <summary>Registers everything needed to load rule sets from configuration files.</summary>
    public static IServiceCollection AddRuleSets(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddRuleSetOptions(configuration);
        services.TryAddSingleton<ExpressionValidator>();
        services.TryAddSingleton<ExpressionEvaluator>();
        services.TryAddSingleton<EvaluateDecision>();
        services.TryAddSingleton<IExpressionReader, JsonExpressionReader>();
        services.TryAddSingleton<JsonRuleSetDefinitionValidator>();
        services.TryAddSingleton<IRuleSetDefinitionValidator>(
            provider => provider.GetRequiredService<JsonRuleSetDefinitionValidator>());
        services.TryAddSingleton<IRuleSchemaProvider, JsonRuleSchemaProvider>();
        services.TryAddSingleton<RuleSetLocation>();
        services.TryAddSingleton<IRuleSetLoader, RuleSetLoader>();
        services.TryAddSingleton<RuleSetStore>();
        services.TryAddSingleton<IRuleSetProvider>(provider => provider.GetRequiredService<RuleSetStore>());
        services.AddMetrics();
        services.TryAddSingleton<RuleSetMetrics>();
        services.TryAddSingleton(new RuleSetWatcherSettings());

        // Order matters: the watcher starts watching before the first load.
        services.AddHostedService<RuleSetWatcher>();
        services.AddHostedService<RuleSetStartupService>();
        return services;
    }

    internal static IServiceCollection AddRuleSetOptions(
        this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<RulesEngineOptions>()
            .Bind(configuration.GetSection(RulesEngineOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        return services;
    }
}
