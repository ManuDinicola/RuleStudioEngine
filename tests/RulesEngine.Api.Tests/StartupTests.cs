using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using RulesEngine.Application.Ports.Driven;
using RulesEngine.Infrastructure.Files;

namespace RulesEngine.Api.Tests;

public sealed class StartupTests
{
    [Fact]
    public void The_service_starts_with_the_shipped_rule_set()
    {
        using var factory = new WebApplicationFactory<Program>();

        var provider = factory.Services.GetRequiredService<IRuleSetProvider>();

        Assert.True(provider.TryGet("loan-eligibility", null, out var ruleSet));
        Assert.Equal(3, ruleSet.Version);
    }

    [Theory]
    [InlineData(
        """
        { "id": "x", "version": 1, "contextSchema": "loan-application",
          "expression": { "kind": "rule", "rule": "no.such-rule" } }
        """,
        "unknown rule 'no.such-rule'")]
    [InlineData(
        """{ "id": "x", "version": 1, "expression": { "kind": "rule", "rule": "loan.has-guarantor" } }""",
        "at 'contextSchema': is required")]
    [InlineData(
        """
        { "id": "x", "version": 1, "contextSchema": "no-such-schema",
          "expression": { "kind": "rule", "rule": "loan.has-guarantor" } }
        """,
        "unknown context schema 'no-such-schema'")]
    [InlineData(
        """
        { "id": "x", "version": 1, "contextSchema": "loan-application", "expression": { "kind": "or", "children": [
          { "kind": "rule", "order": 10, "rule": "loan.has-guarantor" },
          { "kind": "rule", "order": 10, "rule": "loan.has-guarantor" } ] } }
        """,
        "10 is already used by a sibling")]
    public void An_invalid_rule_set_stops_startup_and_logs_the_file_and_error(string content, string expected)
    {
        var folder = Directory.CreateTempSubdirectory("rulesets-");
        try
        {
            File.WriteAllText(Path.Combine(folder.FullName, "bad.v1.json"), content);
            using var api = new TestApi().With("RuleSetsPath", folder.FullName);

            Assert.Throws<RuleSetLoadException>(() => api.StartClient());

            Assert.Contains(api.Logs.Entries, entry =>
                entry.Message.Contains("bad.v1.json", StringComparison.Ordinal)
                && entry.Message.Contains(expected, StringComparison.Ordinal));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }
}
