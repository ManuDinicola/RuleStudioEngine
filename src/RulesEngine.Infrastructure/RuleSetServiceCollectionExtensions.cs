using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using RulesEngine.Application;
using RulesEngine.Domain;
using RulesEngine.Infrastructure.Postgres;

namespace RulesEngine.Infrastructure;

/// <summary>Registers rule-set settings and loading.</summary>
public static class RuleSetServiceCollectionExtensions
{
    /// <summary>
    /// Registers everything needed to load rule sets from the source that <c>RulesEngine:RuleSetSource</c> names:
    /// the rule-set files, or PostgreSQL through <c>ConnectionStrings:RulesEngine</c>.
    /// </summary>
    /// <exception cref="InvalidOperationException">The PostgreSQL source has no connection string.</exception>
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
        services.TryAddSingleton<RuleSetStore>();
        services.TryAddSingleton<IRuleSetProvider>(provider => provider.GetRequiredService<RuleSetStore>());
        services.AddMetrics();
        services.TryAddSingleton<RuleSetMetrics>();

        var source = configuration.GetSection(RulesEngineOptions.SectionName)
            .GetValue<RuleSetSource>(nameof(RulesEngineOptions.RuleSetSource));
        return source == RuleSetSource.Postgres
            ? services.AddPostgresSource(configuration)
            : services.AddFileSource();
    }

    private static IServiceCollection AddFileSource(this IServiceCollection services)
    {
        services.TryAddSingleton<RuleSetLocation>();
        services.TryAddSingleton<IRuleSetLoader, RuleSetLoader>();
        services.TryAddSingleton(new RuleSetWatcherSettings());

        // Order matters: the watcher starts watching before the first load.
        services.AddHostedService<RuleSetWatcher>();
        services.AddHostedService<RuleSetStartupService>();
        return services;
    }

    private static IServiceCollection AddPostgresSource(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(PostgresConnections.Name);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"ConnectionStrings:{PostgresConnections.Name} is required when "
                + $"{RulesEngineOptions.SectionName}:{nameof(RulesEngineOptions.RuleSetSource)} is "
                + $"{nameof(RuleSetSource.Postgres)}.");
        }

        services.TryAddSingleton(_ => new PostgresConnections(connectionString));
        services.TryAddSingleton<PostgresRuleSetLoader>();
        services.AddHostedService<PostgresRuleSetListener>();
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
