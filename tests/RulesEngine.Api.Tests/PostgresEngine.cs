using System.Diagnostics;
using System.Net;

namespace RulesEngine.Api.Tests;

/// <summary>Runs the engine on the PostgreSQL rule-set source and waits for what it should do.</summary>
internal static class PostgresEngine
{
    /// <summary>SPEC 2 section 13: a publish or retire is served within this time.</summary>
    public static readonly TimeSpan Propagation = TimeSpan.FromSeconds(5);

    public const string Guarantor = """{ "kind": "rule", "rule": "loan.has-guarantor" }""";

    public const string Blacklisted = """{ "kind": "rule", "rule": "applicant.is-blacklisted" }""";

    /// <summary>A rule that no longer exists in the engine, as after a C# rule was removed.</summary>
    public const string Removed = """{ "kind": "rule", "rule": "loan.removed-rule" }""";

    public static TestApi Create(string connectionString, int? pollSeconds = null)
    {
        var api = new TestApi()
            .With("RuleSetSource", "Postgres")
            .WithHostSetting("ConnectionStrings:RulesEngine", connectionString);
        return pollSeconds is { } poll
            ? api.With("PollSeconds", poll.ToString(System.Globalization.CultureInfo.InvariantCulture))
            : api;
    }

    /// <summary>Evaluates the spec context against a rule set, optionally at a version.</summary>
    public static Task<ApiResponse> EvaluateAsync(TestApi api, string id, int? version = null) =>
        api.PostAsync(
            Requests.Evaluations,
            version is null
                ? $$"""{ "ruleSetId": "{{id}}", "context": {{Requests.Context}} }"""
                : $$"""{ "ruleSetId": "{{id}}", "ruleSetVersion": {{version}}, "context": {{Requests.Context}} }""");

    /// <summary>The version an evaluation without a version used, or null when it was not answered with 200.</summary>
    public static async Task<int?> ServedVersionAsync(TestApi api, string id)
    {
        var response = await EvaluateAsync(api, id);
        return response.Status == HttpStatusCode.OK
            ? response.Json.GetProperty("ruleSetVersion").GetInt32()
            : null;
    }

    public static async Task<bool> IsReadyAsync(TestApi api) =>
        (await api.GetAsync("/health/ready")).Status == HttpStatusCode.OK;

    public static async Task WaitUntilReadyAsync(TestApi api) =>
        await EventuallyAsync(() => IsReadyAsync(api), TimeSpan.FromSeconds(30), "The engine did not become ready.");

    /// <summary>Polls until the condition holds and returns how long that took.</summary>
    public static async Task<TimeSpan> EventuallyAsync(Func<Task<bool>> condition, TimeSpan within, string failure)
    {
        var started = Stopwatch.StartNew();
        while (!await condition())
        {
            Assert.True(started.Elapsed < within, $"{failure} (waited {started.Elapsed.TotalSeconds:0.0} s)");
            await Task.Delay(50, TestContext.Current.CancellationToken);
        }

        return started.Elapsed;
    }

    public static string ProblemType(ApiResponse response) =>
        response.ContentType == "application/problem+json"
            ? response.Json.GetProperty("type").GetString() ?? ""
            : "";
}
