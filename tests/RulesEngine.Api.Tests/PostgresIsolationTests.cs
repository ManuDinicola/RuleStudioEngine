using System.Net;
using static RulesEngine.Api.Tests.PostgresEngine;

namespace RulesEngine.Api.Tests;

/// <summary>D8: a published version that fails validation is isolated, never silently replaced.</summary>
public sealed class PostgresIsolationTests(PostgresServer server)
{
    [Fact]
    public async Task A_broken_active_version_answers_503_while_others_work_and_is_counted()
    {
        await using var database = await server.CreateDatabaseAsync();
        await database.AddRuleSetAsync("loan");
        await database.PublishAsync("loan", 1, Guarantor);
        await database.AddRuleSetAsync("other");
        await database.PublishAsync("other", 1, Guarantor);
        using var api = Create(database.EngineConnectionString);
        await WaitUntilReadyAsync(api);
        using var invalid = new CapturedCounter(api.Services, "rules.ruleset.invalid");

        await database.PublishAsync("loan", 2, Removed);

        await EventuallyAsync(
            async () => (await EvaluateAsync(api, "loan")).Status == HttpStatusCode.ServiceUnavailable,
            Propagation,
            "The broken active version did not answer 503.");
        var problem = (await EvaluateAsync(api, "loan", 2))
            .AssertProblem(HttpStatusCode.ServiceUnavailable, "ruleset-unavailable");
        Assert.False(problem.TryGetProperty("errors", out _));
        (await api.GetAsync("/api/v1/rulesets/loan?version=2"))
            .AssertProblem(HttpStatusCode.ServiceUnavailable, "ruleset-unavailable");
        (await api.GetAsync("/api/v1/rulesets/loan"))
            .AssertProblem(HttpStatusCode.ServiceUnavailable, "ruleset-unavailable");
        Assert.Equal(HttpStatusCode.OK, (await EvaluateAsync(api, "loan", 1)).Status);
        Assert.Equal(1, await ServedVersionAsync(api, "other"));
        Assert.True(await IsReadyAsync(api));

        var count = Assert.Single(invalid.Counts.Distinct(new TagsComparer()));
        Assert.Equal("loan", count["ruleset"]);
        Assert.Equal("2", count["version"]);
        Assert.Contains(
            api.Logs.Entries,
            entry => entry.Message.Contains("loan", StringComparison.Ordinal)
                && entry.Message.Contains("loan.removed-rule", StringComparison.Ordinal));
    }

    // Not a problem the validator reports: it throws while checking the row.
    [Fact]
    public async Task A_version_whose_check_throws_is_isolated_and_only_the_type_is_logged()
    {
        await using var database = await server.CreateDatabaseAsync();
        await database.AddRuleSetAsync("loan");
        await database.PublishAsync("loan", 1, Blacklisted);
        await database.AddRuleSetAsync("other");
        await database.PublishAsync("other", 1, Guarantor);
        using var api = Create(database.EngineConnectionString)
            .WithServices(services => ThrowingParameterBinder.Replace(services, "applicant.is-blacklisted"));

        await WaitUntilReadyAsync(api);

        Assert.Equal(1, await ServedVersionAsync(api, "other"));
        Assert.Equal("ruleset-unavailable", ProblemType(await EvaluateAsync(api, "loan")));
        Assert.Contains(
            api.Logs.Entries,
            entry => entry.Message.Contains("loan", StringComparison.Ordinal)
                && entry.Message.Contains(typeof(OverflowException).FullName!, StringComparison.Ordinal));
        // An entry's text includes any exception attached to it.
        Assert.DoesNotContain(
            api.Logs.Entries, entry => entry.Message.Contains("SECRET", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_broken_older_version_does_not_affect_the_active_one_or_readiness()
    {
        await using var database = await server.CreateDatabaseAsync();
        await database.AddRuleSetAsync("loan");
        await database.PublishAsync("loan", 1, Removed);
        await database.PublishAsync("loan", 2, Guarantor);
        using var api = Create(database.EngineConnectionString);

        await WaitUntilReadyAsync(api);

        Assert.Equal(2, await ServedVersionAsync(api, "loan"));
        Assert.Equal("ruleset-unavailable", ProblemType(await EvaluateAsync(api, "loan", 1)));
    }

    [Fact]
    public async Task Retiring_a_broken_active_version_serves_the_previous_one_again()
    {
        await using var database = await server.CreateDatabaseAsync();
        await database.AddRuleSetAsync("loan");
        await database.PublishAsync("loan", 1, Guarantor);
        await database.PublishAsync("loan", 2, Removed);
        using var api = Create(database.EngineConnectionString);
        await WaitUntilReadyAsync(api);
        Assert.Equal("ruleset-unavailable", ProblemType(await EvaluateAsync(api, "loan")));

        await database.RetireAsync("loan", 2);

        await EventuallyAsync(
            async () => await ServedVersionAsync(api, "loan") == 1, Propagation, "Version 1 was not served.");
    }

    [Fact]
    public async Task Inline_evaluations_are_not_affected_by_the_database()
    {
        await using var database = await server.CreateDatabaseAsync();
        using var api = Create(database.EngineConnectionString);
        await WaitUntilReadyAsync(api);

        var response = await api.PostAsync(Requests.Evaluations, Requests.Inline(Guarantor));

        Assert.Equal(HttpStatusCode.OK, response.Status);
    }

    private sealed class TagsComparer : IEqualityComparer<IReadOnlyDictionary<string, object?>>
    {
        public bool Equals(IReadOnlyDictionary<string, object?>? x, IReadOnlyDictionary<string, object?>? y) =>
            x is not null && y is not null && x.Count == y.Count
            && x.All(pair => y.TryGetValue(pair.Key, out var other) && Equals(pair.Value, other));

        public int GetHashCode(IReadOnlyDictionary<string, object?> obj) => obj.Count;
    }
}
