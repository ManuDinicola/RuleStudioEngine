using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RulesEngine.Infrastructure.Configuration;
using RulesEngine.Rules;

namespace RulesEngine.Infrastructure.Tests;

/// <summary>Builds a real host that loads rule sets with the sample rules.</summary>
internal static class RuleSetHost
{
    public static IHost Build(
        string ruleSetsPath,
        ListLoggerProvider logs,
        string? contentRoot = null,
        Action<IServiceCollection>? configure = null)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings
        {
            ContentRootPath = contentRoot,
        });
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?> { ["RulesEngine:RuleSetsPath"] = ruleSetsPath });
        builder.Logging.AddProvider(logs);
        builder.Services.AddMetrics();
        builder.Services.AddRules(typeof(MinimumAgeRule).Assembly);
        builder.Services.AddRuleSets(builder.Configuration);
        configure?.Invoke(builder.Services);
        return builder.Build();
    }
}
