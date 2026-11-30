using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using RulesEngine.Application.Ports.Driven;
using RulesEngine.Application.Rules;
using RulesEngine.Domain;
using RulesEngine.Infrastructure.Configuration;
using RulesEngine.Infrastructure.Json;
using RulesEngine.Rules;

namespace RulesEngine.Infrastructure.Tests;

public sealed class ParameterBinderTests
{
    [Fact]
    public void Valid_parameters_bind()
    {
        var binding = Bind("applicant.minimum-age", """{ "minimumAge": 18 }""");

        Assert.Empty(binding.Errors);
        Assert.Equal(new MinimumAgeParameters { MinimumAge = 18 }, binding.Value);
    }

    [Theory]
    [InlineData("applicant.minimum-age", null, "parameters are required")]
    [InlineData("applicant.minimum-age", "null", "parameters are required")]
    [InlineData("applicant.minimum-age", "{}", "minimumAge")]
    [InlineData("applicant.minimum-age", """{ "minimumAge": 151 }""", "minimumAge")]
    [InlineData("applicant.minimum-age", """{ "minimumAge": "18" }""", "minimumAge")]
    [InlineData("applicant.minimum-age", """{ "minimumAge": null }""", "minimumAge")]
    [InlineData("applicant.minimum-age", "[18]", "must be a JSON object")]
    [InlineData("applicant.country-in", """{ "countries": [] }""", "countries")]
    [InlineData("applicant.country-in", """{ "countries": ["BEL"] }""", "countries")]
    [InlineData("applicant.country-in", """{ "countries": ["BE", null] }""", "countries[1]")]
    public void Missing_or_invalid_parameters_are_rejected(string ruleId, string? json, string expected)
    {
        var binding = Bind(ruleId, json);

        Assert.Null(binding.Value);
        Assert.Contains(expected, Assert.Single(binding.Errors), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""{ "low": 11, "high": -1 }""")]
    [InlineData("""{ "low": 11 }""")]
    [InlineData("""{ "low": 11, "high": "x" }""")]
    public void Missing_and_invalid_parameter_errors_are_all_reported(string json)
    {
        var binding = new JsonParameterBinder().Bind(Descriptor(typeof(TwoLimits)), JsonElement.Parse(json));

        Assert.Equal(2, binding.Errors.Count);
        Assert.Single(binding.Errors, error => error.StartsWith("low: ", StringComparison.Ordinal));
        Assert.Single(binding.Errors, error => error.StartsWith("high: ", StringComparison.Ordinal));
    }

    [Fact]
    public void An_unknown_parameter_is_an_error()
    {
        var binding = Bind("applicant.minimum-age", """{ "minimumAge": 18, "minimumAg": 1 }""");

        Assert.Null(binding.Value);
        Assert.Equal("minimumAg: is not a known field", Assert.Single(binding.Errors));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("null")]
    [InlineData("{}")]
    public void A_rule_without_parameters_accepts_none(string? json)
    {
        var binding = Bind("loan.has-guarantor", json);

        Assert.Empty(binding.Errors);
        Assert.Equal(new NoParameters(), binding.Value);
    }

    [Theory]
    [InlineData("""{ "x": 1 }""")]
    [InlineData("5")]
    [InlineData("[]")]
    public void A_rule_without_parameters_rejects_any(string json)
    {
        var binding = Bind("loan.has-guarantor", json);

        Assert.Null(binding.Value);
        Assert.Equal("the rule takes no parameters", Assert.Single(binding.Errors));
    }

    [Fact]
    public void Both_binders_are_registered_with_the_rules()
    {
        using var provider = new ServiceCollection()
            .AddRules(typeof(MinimumAgeRule).Assembly)
            .BuildServiceProvider();

        Assert.IsType<JsonContextBinder>(provider.GetRequiredService<IContextBinder>());
        Assert.IsType<JsonParameterBinder>(provider.GetRequiredService<IParameterBinder>());
    }

    private static ParameterBinding Bind(string ruleId, string? json)
    {
        using var provider = new ServiceCollection()
            .AddRules(typeof(MinimumAgeRule).Assembly)
            .BuildServiceProvider();
        Assert.True(provider.GetRequiredService<IRuleRegistry>().TryGet(ruleId, out var rule));

        return new JsonParameterBinder().Bind(rule, json is null ? null : JsonElement.Parse(json));
    }

    private static RuleDescriptor Descriptor(Type parametersType) =>
        new(
            "fake", "fake", typeof(object), typeof(object), parametersType, (_, _, _) => default,
            "fake", false, "fake");

    private sealed record TwoLimits
    {
        [Range(0, 10)]
        public required int Low { get; init; }

        [Range(0, 10)]
        public required int High { get; init; }
    }
}
