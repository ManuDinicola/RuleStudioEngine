using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using RulesEngine.Application.Ports.Driven;
using RulesEngine.Domain;

namespace RulesEngine.Api.Tests;

public sealed class HealthTests
{
    [Theory]
    [InlineData("/health/live")]
    [InlineData("/health/ready")]
    public async Task A_started_service_is_healthy(string path)
    {
        using var api = new TestApi();

        var response = await api.GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.Status);
        Assert.Equal("Healthy", response.Text);
    }

    [Fact]
    public async Task Without_a_loaded_snapshot_the_service_is_alive_but_not_ready()
    {
        using var factory = new TestApi();
        using var withoutRuleSets = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(
            services => services.AddSingleton<IRuleSetProvider>(new NoRuleSets())));
        using var client = withoutRuleSets.CreateClient();

        using var ready = await client.GetAsync(
            new Uri("/health/ready", UriKind.Relative), TestContext.Current.CancellationToken);
        using var live = await client.GetAsync(
            new Uri("/health/live", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, ready.StatusCode);
        Assert.Equal(
            "Unhealthy", await ready.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(HttpStatusCode.OK, live.StatusCode);
    }

    [Fact]
    public async Task A_failed_reload_leaves_the_service_ready()
    {
        using var folder = new TempRuleSets();
        folder.Add("a.json", "a", 1);
        using var api = new TestApi().With("RuleSetsPath", folder.Path);
        using var client = api.StartClient();

        await File.WriteAllTextAsync(
            Path.Combine(folder.Path, "a.json"), "nonsense", TestContext.Current.CancellationToken);
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!api.Logs.Entries.Any(entry => entry.Message.Contains("previous ones stay active", StringComparison.Ordinal)))
        {
            Assert.True(DateTime.UtcNow < deadline, "The reload did not fail within 5 seconds.");
            await Task.Delay(25, TestContext.Current.CancellationToken);
        }

        Assert.Equal(HttpStatusCode.OK, (await api.GetAsync("/health/ready")).Status);
    }

    [Fact]
    public async Task Health_checks_are_not_part_of_the_api_document()
    {
        using var api = new TestApi();

        var document = (await api.GetAsync("/openapi/v1.json")).Json;

        Assert.DoesNotContain(
            document.GetProperty("paths").EnumerateObject(),
            path => path.Name.StartsWith("/health", StringComparison.Ordinal));
    }

    private sealed class NoRuleSets : IRuleSetProvider
    {
        public IReadOnlyList<RuleSet> RuleSets => [];

        public bool IsLoaded => false;

        public bool TryGet(string id, int? version, [NotNullWhen(true)] out RuleSet? ruleSet)
        {
            ruleSet = null;
            return false;
        }

        public bool TryGetDefinition(string id, int? version, out JsonElement definition)
        {
            definition = default;
            return false;
        }

        public bool IsUnavailable(string id, int? version) => true;
    }
}
