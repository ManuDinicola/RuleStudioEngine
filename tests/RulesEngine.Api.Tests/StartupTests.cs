using System.Collections.Concurrent;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using RulesEngine.Application;
using RulesEngine.Infrastructure;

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
            using var logs = new CapturedLogs();
            using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            {
                builder.UseSetting("RulesEngine:RuleSetsPath", folder.FullName);
                builder.ConfigureLogging(logging => logging.AddProvider(logs));
            });

            Assert.Throws<RuleSetLoadException>(() => factory.CreateClient());

            Assert.Contains(logs.Messages, message =>
                message.Contains("bad.v1.json", StringComparison.Ordinal)
                && message.Contains(expected, StringComparison.Ordinal));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    private sealed class CapturedLogs : ILoggerProvider, ILogger
    {
        private readonly ConcurrentQueue<string> _messages = new();

        public IEnumerable<string> Messages => _messages;

        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter) => _messages.Enqueue(formatter(state, exception));

        public void Dispose()
        {
        }
    }
}
