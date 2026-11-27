using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace RulesEngine.Infrastructure.Tests;

public sealed class OptionsTests
{
    [Fact]
    public void Defaults_match_the_spec()
    {
        var options = new RulesEngineOptions();

        Assert.Equal("rulesets", options.RuleSetsPath);
        Assert.True(options.AllowInlineExpressions);
        Assert.Equal(10, options.MaxDepth);
        Assert.Equal(200, options.MaxNodes);
        Assert.Equal(262144, options.MaxRequestBodyBytes);
    }

    [Theory]
    [InlineData("RuleSetsPath", "   ")]
    [InlineData("MaxDepth", "0")]
    [InlineData("MaxDepth", "101")]
    [InlineData("MaxNodes", "0")]
    [InlineData("MaxRequestBodyBytes", "0")]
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

        var options = provider.GetRequiredService<IOptions<RulesEngineOptions>>().Value;

        Assert.Equal(int.Parse(value, System.Globalization.CultureInfo.InvariantCulture), options.MaxDepth);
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
