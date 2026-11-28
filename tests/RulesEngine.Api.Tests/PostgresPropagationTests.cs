using System.Net;
using static RulesEngine.Api.Tests.PostgresEngine;

namespace RulesEngine.Api.Tests;

/// <summary>D6, D7 and section 13 Propagation: what Studio writes is served by the engine.</summary>
public sealed class PostgresPropagationTests(PostgresServer server)
{
    [Fact]
    public async Task A_version_published_by_insert_and_notify_is_served_within_5_seconds()
    {
        await using var database = await server.CreateDatabaseAsync();
        await database.AddRuleSetAsync("loan");
        await database.PublishAsync("loan", 1, Guarantor);
        using var api = Create(database.EngineConnectionString);
        await WaitUntilReadyAsync(api);
        Assert.Equal(1, await ServedVersionAsync(api, "loan"));

        await database.PublishAsync("loan", 2, Blacklisted);

        await EventuallyAsync(
            async () => await ServedVersionAsync(api, "loan") == 2, Propagation, "Version 2 was not served.");
        var decision = (await EvaluateAsync(api, "loan")).Json.GetProperty("decision").GetBoolean();
        Assert.False(decision);
        Assert.Equal(HttpStatusCode.OK, (await EvaluateAsync(api, "loan", 1)).Status);
    }

    [Fact]
    public async Task The_definition_is_built_from_the_columns()
    {
        await using var database = await server.CreateDatabaseAsync();
        await database.AddRuleSetAsync("loan", description: "Can the applicant get a loan?");
        await database.PublishAsync("loan", 1, Guarantor, mode: "Full");
        using var api = Create(database.EngineConnectionString);
        await WaitUntilReadyAsync(api);

        var definition = (await api.GetAsync("/api/v1/rulesets/loan?version=1")).Json;

        Assert.Equal("loan", definition.GetProperty("id").GetString());
        Assert.Equal(1, definition.GetProperty("version").GetInt32());
        Assert.Equal("Can the applicant get a loan?", definition.GetProperty("description").GetString());
        Assert.Equal("Full", definition.GetProperty("evaluationMode").GetString());
        Assert.Equal("loan-application", definition.GetProperty("contextSchema").GetString());
        Assert.Equal("loan.has-guarantor", definition.GetProperty("expression").GetProperty("rule").GetString());
        var trace = (await api.PostAsync(
            Requests.Evaluations,
            $$"""{ "ruleSetId": "loan", "context": {{Requests.Context}}, "options": { "includeTrace": true } }"""))
            .Json.GetProperty("trace");
        Assert.Equal(1, trace.GetArrayLength());
    }

    [Fact]
    public async Task Retiring_the_active_version_falls_back_within_5_seconds()
    {
        await using var database = await server.CreateDatabaseAsync();
        await database.AddRuleSetAsync("loan");
        await database.PublishAsync("loan", 1, Guarantor);
        await database.PublishAsync("loan", 2, Blacklisted);
        using var api = Create(database.EngineConnectionString);
        await WaitUntilReadyAsync(api);
        Assert.Equal(2, await ServedVersionAsync(api, "loan"));

        await database.RetireAsync("loan", 2);

        await EventuallyAsync(
            async () => await ServedVersionAsync(api, "loan") == 1, Propagation, "Version 1 was not served.");
        (await EvaluateAsync(api, "loan", 2)).AssertProblem(HttpStatusCode.NotFound, "ruleset-not-found");
        (await api.GetAsync("/api/v1/rulesets/loan?version=2"))
            .AssertProblem(HttpStatusCode.NotFound, "ruleset-not-found");
    }

    [Fact]
    public async Task Retiring_the_only_version_leaves_no_active_version()
    {
        await using var database = await server.CreateDatabaseAsync();
        await database.AddRuleSetAsync("loan");
        await database.PublishAsync("loan", 1, Guarantor);
        using var api = Create(database.EngineConnectionString);
        await WaitUntilReadyAsync(api);

        await database.RetireAsync("loan", 1);

        await EventuallyAsync(
            async () => (await EvaluateAsync(api, "loan")).Status == HttpStatusCode.NotFound,
            Propagation,
            "The retired rule set was still served.");
        Assert.True(await IsReadyAsync(api));
    }

    [Fact]
    public async Task An_archived_rule_set_answers_404_and_others_keep_working()
    {
        await using var database = await server.CreateDatabaseAsync();
        await database.AddRuleSetAsync("loan");
        await database.PublishAsync("loan", 1, Guarantor);
        await database.AddRuleSetAsync("other");
        await database.PublishAsync("other", 1, Guarantor);
        using var api = Create(database.EngineConnectionString);
        await WaitUntilReadyAsync(api);

        await database.ArchiveAsync("loan");

        await EventuallyAsync(
            async () => (await EvaluateAsync(api, "loan")).Status == HttpStatusCode.NotFound,
            Propagation,
            "The archived rule set was still served.");
        (await EvaluateAsync(api, "loan", 1)).AssertProblem(HttpStatusCode.NotFound, "ruleset-not-found");
        (await api.GetAsync("/api/v1/rulesets/loan")).AssertProblem(HttpStatusCode.NotFound, "ruleset-not-found");
        Assert.Equal(1, await ServedVersionAsync(api, "other"));
        var listed = (await api.GetAsync("/api/v1/rulesets")).Json.EnumerateArray()
            .Select(item => item.GetProperty("id").GetString());
        Assert.Equal(["other"], listed);
    }

    [Fact]
    public async Task The_poll_picks_up_a_change_without_a_notification()
    {
        await using var database = await server.CreateDatabaseAsync();
        await database.AddRuleSetAsync("loan");
        await database.PublishAsync("loan", 1, Guarantor);
        using var api = Create(database.EngineConnectionString, pollSeconds: 1);
        await WaitUntilReadyAsync(api);

        await database.PublishAsync("loan", 2, Blacklisted, notify: false);

        await EventuallyAsync(
            async () => await ServedVersionAsync(api, "loan") == 2, Propagation, "The poll did not load version 2.");
    }

    [Fact]
    public async Task Without_a_poll_a_change_without_a_notification_is_not_served()
    {
        await using var database = await server.CreateDatabaseAsync();
        await database.AddRuleSetAsync("loan");
        await database.PublishAsync("loan", 1, Guarantor);
        using var api = Create(database.EngineConnectionString);
        await WaitUntilReadyAsync(api);

        await database.PublishAsync("loan", 2, Blacklisted, notify: false);
        await Task.Delay(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);

        // Shows that the other tests see notifications at work, not the poll (default 60 s).
        Assert.Equal(1, await ServedVersionAsync(api, "loan"));
    }

    [Fact]
    public async Task An_empty_database_is_a_successful_load()
    {
        await using var database = await server.CreateDatabaseAsync();
        using var api = Create(database.EngineConnectionString);

        await WaitUntilReadyAsync(api);

        Assert.Equal("[]", (await api.GetAsync("/api/v1/rulesets")).Text);
    }
}
