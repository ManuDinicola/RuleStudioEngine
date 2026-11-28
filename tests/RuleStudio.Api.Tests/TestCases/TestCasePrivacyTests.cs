using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using RuleStudio.Api.Tests.Persistence;
using static RuleStudio.Api.Tests.RuleSets.RuleSetHost;
using static RuleStudio.Api.Tests.Validation.CheckFixtures;

namespace RuleStudio.Api.Tests.TestCases;

/// <summary>Contexts and reasons may hold personal data: they reach no log and no audit event.</summary>
public sealed class TestCasePrivacyTests(StudioDatabaseServer server)
{
    private const string Secret = "Zq7SecretMarker";

    // The country is the marker, so the reason of the country rule quotes it. The short member "m" comes first in
    // jsonb: PostgreSQL quotes only the start of each column of a failing row.
    private static readonly string Context = SpecContext
        .Replace("FR", Secret, StringComparison.Ordinal)
        .Replace("{ \"applicant\"", $"{{ \"m\": \"{Secret}\", \"applicant\"", StringComparison.Ordinal);

    [Fact]
    public async Task Neither_logs_nor_the_audit_hold_a_context_also_when_saves_fail()
    {
        var logs = new CapturingLoggerProvider();
        await using var host = await HostAsync(server, configure: services => services.AddLogging(logging =>
        {
            logging.AddProvider(logs);
            logging.AddFilter<CapturingLoggerProvider>(null, LogLevel.Trace);
        }));
        using var editor = await host.EditorAsync();

        await CreateCaseAsync(editor, "one", Context);
        var two = await CreateCaseAsync(editor, "two", Context);

        // Saves the database refuses: a duplicate name on insert and on update.
        using var duplicate = await SendAsync(editor, HttpMethod.Post, Cases, Case("one", Context));
        using var rename = await SendAsync(editor, HttpMethod.Put, $"{Cases}/{two}", Case("one", Context));
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, rename.StatusCode);

        var run = await PostOkAsync(editor, TestRun, TestRunBody(SpecGraph(), Context));
        Assert.Contains(Secret, run.GetRawText(), StringComparison.Ordinal);
        await PostOkAsync(editor, Run);
        using var invalid = await SendAsync(
            editor, HttpMethod.Post, TestRun, TestRunBody(SpecGraph(), $$"""{ "amount": "{{Secret}}" }"""));
        using var unreadable = await SendAsync(
            editor, HttpMethod.Post, Cases, Case("x", $$"""{ "a": "{{Secret}}", }"""));
        using var badNumber = await SendAsync(
            editor, HttpMethod.Post, Cases, Case("x", $$"""{ "a": "{{Secret}}", "b": 1e200000 }"""));
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, unreadable.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, badNumber.StatusCode);

        // Commands that fail in a way Studio does not expect. PostgreSQL's detail would quote the whole row.
        await host.Database.ExecuteAsAdminAsync(
            "alter table rules.test_case add constraint refuse_all check (name = '') not valid");
        using var failed = await SendAsync(editor, HttpMethod.Post, Cases, Case("three", Context));
        using var failedUpdate = await SendAsync(editor, HttpMethod.Put, $"{Cases}/{two}", Case("four", Context));
        Assert.Equal(HttpStatusCode.InternalServerError, failed.StatusCode);
        Assert.Equal(HttpStatusCode.InternalServerError, failedUpdate.StatusCode);

        // The failures were logged, so the check below looks at them.
        Assert.Contains(logs.Entries, e => e.Contains("test_case_rule_set_id_name_key", StringComparison.Ordinal));
        Assert.Contains(logs.Entries, e => e.Contains("refuse_all", StringComparison.Ordinal));
        Assert.DoesNotContain(logs.Entries, entry => entry.Contains(Secret, StringComparison.Ordinal));
        Assert.DoesNotContain(
            await host.AuditAsync(),
            e => JsonSerializer.Serialize(e).Contains(Secret, StringComparison.Ordinal));
    }
}
