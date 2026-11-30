using Microsoft.Extensions.DependencyInjection;
using RuleStudio.Application.Ports;
using RuleStudio.Application.TestCases;
using RuleStudio.Application.TestRuns;
using RuleStudio.Application.Validation;

namespace RuleStudio.Infrastructure.TestCases;

/// <summary>Registers validation, test runs and test cases.</summary>
public static class TestingServiceCollectionExtensions
{
    /// <summary>
    /// Adds <see cref="GraphValidationService"/>, <see cref="TestRunService"/>, <see cref="TestCaseService"/> and
    /// what they need. The stores of rule sets and conditions, the audit writer and the clock come with
    /// <c>AddRuleSets</c> and <c>AddConditions</c>.
    /// </summary>
    public static IServiceCollection AddTesting(this IServiceCollection services)
    {
        services.AddMetrics();
        services.AddSingleton<ValidationMetrics>();
        services.AddScoped<ITestCaseStore, TestCaseStore>();
        services.AddScoped<GraphValidationService>();
        services.AddScoped<TestRunService>();
        services.AddScoped<TestCaseRunner>();
        services.AddScoped<TestCaseService>();
        return services;
    }
}
