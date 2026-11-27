using System.Globalization;
using System.Net;
using Microsoft.Extensions.Logging;

namespace RulesEngine.Api.Tests;

public sealed class PrivacyTests
{
    private const string EvaluationCategory = "RulesEngine.Api.Evaluations";

    // Distinctive values, so that any copy of them is recognisable. The last two are fragments of rule reasons.
    private static readonly string[] MustNotAppear =
        ["SECRETLAND", "987654321", "SECRET-AGE", "SECRET-MESSAGE", "is not in [", "is below"];

    private const string Personal = """
        {
          "applicant": { "age": 16, "countryCode": "SECRETLAND", "isBlacklisted": false },
          "amount": 987654321,
          "hasGuarantor": false
        }
        """;

    [Theory]
    [InlineData("Warning")]
    [InlineData("Information")]
    public async Task Default_level_logs_and_error_responses_hold_no_personal_data(string frameworkLevel)
    {
        using var api = new TestApi { CaptureDefaultLevels = true }
            .WithHostSetting("Logging:LogLevel:Microsoft.AspNetCore", frameworkLevel);
        var options = """, "options": { "evaluationMode": "Full", "includeTrace": true } }""";

        // A decision whose trace carries reasons that quote the context.
        var decided = await api.PostAsync(
            Requests.Evaluations,
            $$"""{ "ruleSetId": "loan-eligibility", "context": {{Personal}}""" + options);
        Assert.Contains("SECRETLAND is not in [", decided.Text, StringComparison.Ordinal);

        var badContext = await api.PostAsync(
            Requests.Evaluations,
            Requests.ForRuleSet(
                """{ "applicant": { "age": "SECRET-AGE", "countryCode": "SECRETLAND" }, "amount": 987654321 }"""));
        var badBody = await api.PostAsync(
            Requests.Evaluations, """{ "ruleSetId": "a", "context": { "name": "SECRETLAND", } }""");
        var notFound = await api.PostAsync(
            Requests.Evaluations, $$"""{ "ruleSetId": "unknown", "context": {{Personal}} }""");
        var badExpression = await api.PostAsync(
            Requests.Evaluations, Requests.Inline("""{ "kind": "nand" }""", Personal));
        api.Rules.Replacements["loan.has-guarantor"] =
            _ => throw new InvalidOperationException("SECRET-MESSAGE about SECRETLAND and 987654321");
        var failed = await api.PostAsync(Requests.Evaluations, Requests.ForRuleSet(Personal.Replace(
            "\"age\": 16", "\"age\": 30", StringComparison.Ordinal)));

        Assert.Equal(HttpStatusCode.InternalServerError, failed.Status);
        foreach (var response in new[] { badContext, badBody, notFound, badExpression, failed })
        {
            Assert.NotEqual(HttpStatusCode.OK, response.Status);
            AssertHoldsNone(response.Text);
        }

        var logged = api.Logs.Entries.Where(entry => entry.Level >= LogLevel.Information).ToList();
        Assert.Contains(logged, entry => entry.Category == EvaluationCategory);
        Assert.All(logged, entry => AssertHoldsNone(entry.Message));
    }

    [Fact]
    public async Task An_evaluation_is_logged_with_id_rule_set_version_decision_and_duration()
    {
        using var api = new TestApi { CaptureDefaultLevels = true };

        var response = await api.PostAsync(Requests.Evaluations, Requests.Spec);

        var log = Assert.Single(api.Logs.Entries, entry => entry.Category == EvaluationCategory);
        Assert.Equal(LogLevel.Information, log.Level);
        var id = response.Json.GetProperty("evaluationId").GetGuid();
        var duration = response.Json.GetProperty("durationMs").GetDouble();
        Assert.Equal(
            string.Create(
                CultureInfo.InvariantCulture,
                $"Evaluation {id} of rule set loan-eligibility version 3: decision True in {duration} ms"),
            log.Message);
    }

    private static void AssertHoldsNone(string text) =>
        Assert.All(MustNotAppear, value => Assert.DoesNotContain(value, text, StringComparison.Ordinal));
}
