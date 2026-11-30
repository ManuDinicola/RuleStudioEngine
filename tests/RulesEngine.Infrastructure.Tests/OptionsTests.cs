using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using RulesEngine.Application.Evaluation;
using RulesEngine.Infrastructure.Configuration;
using RulesEngine.Infrastructure.Postgres;

namespace RulesEngine.Infrastructure.Tests;

public sealed class OptionsTests
{
    [Fact]
    public void Defaults_match_the_spec()
    {
        var options = new RulesEngineOptions();
        var limits = new EvaluationLimitOptions();

        Assert.Equal("rulesets", options.RuleSetsPath);
        Assert.True(limits.AllowInlineExpressions);
        Assert.Equal(10, limits.MaxDepth);
        Assert.Equal(200, limits.MaxNodes);
        Assert.Equal(262144, limits.MaxRequestBodyBytes);
        Assert.Equal(RuleSetSource.Files, options.RuleSetSource);
        Assert.Equal(60, options.PollSeconds);
    }

    [Fact]
    public void The_postgres_source_needs_a_connection_string()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["RulesEngine:RuleSetSource"] = "Postgres" })
            .Build();

        var thrown = Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddRuleSets(configuration));

        Assert.Contains("ConnectionStrings:RulesEngine", thrown.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_postgres_source_replaces_the_file_loading()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["RulesEngine:RuleSetSource"] = "Postgres",
                ["ConnectionStrings:RulesEngine"] = "Host=localhost;Database=rules",
            })
            .Build();

        var services = new ServiceCollection().AddRuleSets(configuration);

        var hosted = services.Where(service => service.ServiceType == typeof(IHostedService))
            .Select(service => service.ImplementationType);
        Assert.Equal([typeof(PostgresRuleSetListener)], hosted);
    }

    [Theory]
    [InlineData("RuleSetsPath", "   ")]
    [InlineData("MaxDepth", "0")]
    [InlineData("MaxDepth", "101")]
    [InlineData("MaxNodes", "0")]
    [InlineData("MaxRequestBodyBytes", "0")]
    [InlineData("PollSeconds", "0")]
    public async Task Invalid_settings_stop_the_host_from_starting(string setting, string value)
    {
        using var host = BuildHost(setting, value);

        var thrown = await Assert.ThrowsAsync<OptionsValidationException>(
            () => host.StartAsync(TestContext.Current.CancellationToken));

        Assert.Contains(setting, thrown.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("MaxDepth", "1")]
    [InlineData("MaxDepth", "100")]
    public void Settings_are_bound_from_the_rules_engine_section(string setting, string value)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [$"RulesEngine:{setting}"] = value })
            .Build();
        using var provider = new ServiceCollection().AddRuleSets(configuration).BuildServiceProvider();

        var limits = provider.GetRequiredService<IOptions<EvaluationLimitOptions>>().Value;

        Assert.Equal(int.Parse(value, System.Globalization.CultureInfo.InvariantCulture), limits.MaxDepth);
    }

    private static IHost BuildHost(string setting, string value)
    {
        var builder = Host.CreateEmptyApplicationBuilder(null);
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?> { [$"RulesEngine:{setting}"] = value });

        // Only the settings are under test here; no rule sets are loaded.
        builder.Services.AddRuleSetOptions(builder.Configuration);
        return builder.Build();
    }
}
