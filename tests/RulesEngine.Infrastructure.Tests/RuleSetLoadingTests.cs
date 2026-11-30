using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RulesEngine.Application.Evaluation;
using RulesEngine.Application.Ports.Driven;
using RulesEngine.Domain;
using RulesEngine.Infrastructure.Configuration;
using RulesEngine.Infrastructure.Files;
using RulesEngine.Infrastructure.Tests.FakeRules;
using RulesEngine.Rules;

namespace RulesEngine.Infrastructure.Tests;

public sealed class RuleSetLoadingTests : IDisposable
{
    private readonly RuleSetFolder _folder = new();
    private readonly ListLoggerProvider _logs = new();

    public void Dispose()
    {
        _folder.Dispose();
        _logs.Dispose();
    }

    [Fact]
    public async Task The_sample_rule_set_is_loaded()
    {
        _folder.Write("loan-eligibility.v3.json", SampleRuleSet.Json);

        using var host = await StartAsync();

        Assert.True(Provider(host).TryGet("loan-eligibility", null, out var ruleSet));
        Assert.Equal(3, ruleSet.Version);
        Assert.Equal(EvaluationMode.ShortCircuit, ruleSet.Mode);
        Assert.Equal("Can the applicant get a consumer loan?", ruleSet.Description);
        Assert.Equal("loan-application", ruleSet.ContextSchema);
        Assert.Equal(3, Assert.IsType<GroupNode>(ruleSet.Root).Children.Count);
    }

    [Fact]
    public async Task Versions_are_chosen_by_number_and_the_highest_is_the_default()
    {
        // File names deliberately disagree with the content, which is authoritative.
        _folder.Write("a.json", RuleSetFolder.Json("loan", 10));
        _folder.Write("b.json", RuleSetFolder.Json("loan", 9));
        _folder.Write("loan.v99.json", RuleSetFolder.Json("other", 1));

        using var host = await StartAsync();
        var provider = Provider(host);

        Assert.True(provider.TryGet("loan", null, out var highest));
        Assert.Equal(10, highest.Version);
        Assert.True(provider.TryGet("loan", 9, out var older));
        Assert.Equal(9, older.Version);
        Assert.False(provider.TryGet("loan", 11, out _));
        Assert.False(provider.TryGet("unknown", null, out _));
        Assert.False(provider.TryGet("LOAN", null, out _));
        Assert.Equal(
            [("loan", 9), ("loan", 10), ("other", 1)],
            provider.RuleSets.Select(ruleSet => (ruleSet.Id, ruleSet.Version)));
    }

    [Fact]
    public async Task A_duplicate_id_and_version_names_both_files()
    {
        _folder.Write("first.json", RuleSetFolder.Json("loan", 1));
        _folder.Write("second.json", RuleSetFolder.Json("loan", 1));

        var error = Assert.Single((await StartFailingAsync()).Errors);

        Assert.Equal("second.json", error.File);
        Assert.Contains("first.json", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Errors_of_every_file_are_reported_and_logged_with_the_file_name()
    {
        _folder.Write("good.json", RuleSetFolder.Json("good", 1));
        _folder.Write("unknown.json", RuleSetFolder.Json("x", 1, "no.such-rule"));
        _folder.Write(
            "orders.json",
            """
            { "id": "y", "version": 0, "contextSchema": "loan-application", "expression": { "kind": "and", "children": [
              { "kind": "rule", "order": 10, "rule": "loan.has-guarantor" },
              { "kind": "rule", "order": 10, "rule": "loan.has-guarantor" } ] } }
            """);

        var thrown = await StartFailingAsync();

        Assert.Equal(
            [
                new RuleSetFileError("orders.json", "version", "must be a whole number of at least 1"),
                new RuleSetFileError("orders.json", "expression.children[1].order", "10 is already used by a sibling"),
                new RuleSetFileError("unknown.json", "expression.rule", "unknown rule 'no.such-rule'"),
            ],
            thrown.Errors);
        foreach (var error in thrown.Errors)
        {
            Assert.Contains(error.Message, thrown.Message, StringComparison.Ordinal);
            Assert.Single(_logs.Entries, entry => entry.Level == LogLevel.Critical
                && entry.Message.Contains(error.File, StringComparison.Ordinal)
                && entry.Message.Contains(error.Message, StringComparison.Ordinal));
        }
    }

    [Theory]
    [InlineData("", "is required")]
    [InlineData("\"contextSchema\": \"no-such-schema\",", "unknown context schema 'no-such-schema'")]
    public async Task A_file_without_a_known_context_schema_stops_startup(string member, string message)
    {
        _folder.Write(
            "loan.json",
            $$"""
            { "id": "x", "version": 1, {{member}}
              "expression": { "kind": "rule", "rule": "loan.has-guarantor" } }
            """);

        var thrown = await StartFailingAsync();

        Assert.Equal(new RuleSetFileError("loan.json", "contextSchema", message), Assert.Single(thrown.Errors));
    }

    [Fact]
    public async Task A_file_with_a_rule_of_another_context_schema_stops_startup()
    {
        _folder.Write(
            "loan.json",
            """
            { "id": "x", "version": 1, "contextSchema": "fake-input",
              "expression": { "kind": "rule", "rule": "loan.has-guarantor" } }
            """);
        using var host = RuleSetHost.Build(
            _folder.Root,
            _logs,
            configure: services => services.AddRules(
                [.. typeof(MinimumAgeRule).Assembly.GetTypes(), typeof(FakeInput)]));

        var thrown = await Assert.ThrowsAsync<RuleSetLoadException>(
            () => host.StartAsync(TestContext.Current.CancellationToken));

        Assert.Equal(
            new RuleSetFileError(
                "loan.json",
                "expression.rule",
                "rule 'loan.has-guarantor' reads context schema 'loan-application', not 'fake-input'"),
            Assert.Single(thrown.Errors));
    }

    [Fact]
    public async Task A_missing_folder_stops_startup()
    {
        var thrown = await StartFailingAsync(_folder.PathOf("absent"));

        Assert.Contains("does not exist", Assert.Single(thrown.Errors).Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("notes.txt")]
    public async Task A_folder_without_rule_set_files_stops_startup(string? otherFile)
    {
        if (otherFile is not null)
        {
            _folder.Write(otherFile, "hello");
        }

        var thrown = await StartFailingAsync();

        Assert.Contains("no *.json file", Assert.Single(thrown.Errors).Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Temporary_hidden_other_and_nested_files_are_ignored()
    {
        _folder.Write("loan.json", RuleSetFolder.Json("loan", 1));
        _folder.Write("loan.json.tmp", "{");
        _folder.Write("loan.json~", "{");
        _folder.Write("loan.jsonx", "{");
        _folder.Write(".#loan.json", "{");
        _folder.Write("notes.txt", "{");
        Directory.CreateDirectory(_folder.PathOf("nested"));
        _folder.Write(Path.Combine("nested", "bad.json"), "{");

        using var host = await StartAsync();

        Assert.Single(Provider(host).RuleSets);
    }

    [Theory]
    [InlineData("")]
    [InlineData("nonsense")]
    [InlineData("[]")]
    public async Task An_unusable_file_is_reported_by_name(string content)
    {
        _folder.Write("broken.json", content);

        var thrown = await StartFailingAsync();

        Assert.Equal("broken.json", Assert.Single(thrown.Errors).File);
    }

    [Fact]
    public async Task A_locked_file_is_a_file_error_not_a_crash()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "File locks are only enforced on Windows.");
        _folder.Write("locked.json", RuleSetFolder.Json("loan", 1));
        await using var held = new FileStream(
            _folder.PathOf("locked.json"), FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        var error = Assert.Single((await StartFailingAsync()).Errors);

        Assert.Equal(new RuleSetFileError("locked.json", "", "could not be read"), error);
    }

    [Fact]
    public async Task The_configured_limits_apply()
    {
        _folder.Write("loan.json", SampleRuleSet.Json);
        using var host = RuleSetHost.Build(_folder.Root, _logs);
        host.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<EvaluationLimitOptions>>().Value.MaxDepth = 2;

        var thrown = await Assert.ThrowsAsync<RuleSetLoadException>(
            () => host.StartAsync(TestContext.Current.CancellationToken));

        Assert.Contains("depth of 2", Assert.Single(thrown.Errors).Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_relative_path_starts_at_the_content_root()
    {
        Directory.CreateDirectory(_folder.PathOf("my-rules"));
        _folder.Write(Path.Combine("my-rules", "loan.json"), RuleSetFolder.Json("loan", 1));

        using var host = RuleSetHost.Build("my-rules", _logs, contentRoot: _folder.Root);
        await host.StartAsync(TestContext.Current.CancellationToken);

        Assert.Single(Provider(host).RuleSets);
    }

    [Fact]
    public async Task A_definition_is_returned_as_written()
    {
        _folder.Write("loan.v3.json", SampleRuleSet.Json);
        _folder.Write("loan.v1.json", RuleSetFolder.Json("loan-eligibility", 1));
        using var host = await StartAsync();
        var provider = Provider(host);

        Assert.True(provider.TryGetDefinition("loan-eligibility", null, out var latest));
        Assert.True(provider.TryGetDefinition("loan-eligibility", 1, out var first));
        Assert.False(provider.TryGetDefinition("loan-eligibility", 2, out _));
        Assert.False(provider.TryGetDefinition("unknown", null, out _));

        Assert.True(JsonElement.DeepEquals(JsonElement.Parse(SampleRuleSet.Json), latest));
        Assert.Equal(1, first.GetProperty("version").GetInt32());
    }

    private static IRuleSetProvider Provider(IHost host) => host.Services.GetRequiredService<IRuleSetProvider>();

    private async Task<IHost> StartAsync()
    {
        var host = RuleSetHost.Build(_folder.Root, _logs);
        await host.StartAsync(TestContext.Current.CancellationToken);
        return host;
    }

    private async Task<RuleSetLoadException> StartFailingAsync(string? path = null)
    {
        using var host = RuleSetHost.Build(path ?? _folder.Root, _logs);
        return await Assert.ThrowsAsync<RuleSetLoadException>(
            () => host.StartAsync(TestContext.Current.CancellationToken));
    }
}
