using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using RulesEngine.Domain;

namespace RulesEngine.Api.Tests;

/// <summary>Every row of the error table in section 7, and the failures around them.</summary>
public sealed class ErrorTests
{
    [Theory]
    [InlineData("""{ "context": {} }""", "exactly one of 'ruleSetId' or 'expression'")]
    [InlineData("""{ "ruleSetId": "a", "expression": {}, "context": {} }""", "exactly one of 'ruleSetId' or 'expression'")]
    [InlineData("""{ "ruleSetId": "", "context": {} }""", "non-empty string")]
    [InlineData("""{ "ruleSetId": 5, "context": {} }""", "non-empty string")]
    [InlineData("""{ "ruleSetId": "a", "ruleSetVersion": 0, "context": {} }""", "whole number of at least 1")]
    [InlineData("""{ "ruleSetId": "a", "ruleSetVersion": "3", "context": {} }""", "whole number of at least 1")]
    [InlineData("""{ "expression": {}, "ruleSetVersion": 3, "context": {} }""", "only allowed with 'ruleSetId'")]
    [InlineData("""{ "ruleSetId": "a", "ruleSetVerion": 3, "context": {} }""", "is not a known field")]
    [InlineData("""{ "RuleSetId": "a", "ruleSetId": "a", "context": {} }""", "is not a known field")]
    [InlineData("""{ "ruleSetId": "a", "context": {}, "options": 5 }""", "must be a JSON object")]
    [InlineData("""{ "ruleSetId": "a", "context": {}, "options": { "includTrace": true } }""", "is not a known field")]
    [InlineData("""{ "ruleSetId": "a", "context": {}, "options": { "includeTrace": "yes" } }""", "must be true or false")]
    [InlineData("""{ "ruleSetId": "a", "context": {}, "options": { "evaluationMode": "full" } }""", "'ShortCircuit' or 'Full'")]
    [InlineData("""{ "ruleSetId": "a", "context": {}, "options": { "evaluationMode": 1 } }""", "'ShortCircuit' or 'Full'")]
    [InlineData("""{ "expression": {}, "context": {} }""", "is required with 'expression'")]
    [InlineData("""{ "expression": {}, "contextSchema": null, "context": {} }""", "is required with 'expression'")]
    [InlineData("""{ "expression": {}, "contextSchema": " ", "context": {} }""", "non-empty string")]
    [InlineData("""{ "expression": {}, "contextSchema": 5, "context": {} }""", "non-empty string")]
    [InlineData("""{ "ruleSetId": "a", "contextSchema": "loan-application", "context": {} }""", "only allowed with 'expression'")]
    public async Task A_badly_shaped_request_is_invalid(string body, string message)
    {
        using var api = new TestApi();

        var response = await api.PostAsync(Requests.Evaluations, body);

        var problem = response.AssertProblem(HttpStatusCode.BadRequest, "request-invalid");
        Assert.Contains(
            problem.GetProperty("errors").EnumerateArray(),
            error => error.GetProperty("message").GetString()!.Contains(message, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("{")]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("\"text\"")]
    [InlineData("""{ "ruleSetId": "a", } """)]
    [InlineData("""{ /* note */ "ruleSetId": "a" }""")]
    [InlineData("""{ "ruleSetId": "a", "ruleSetId": "b", "context": {} }""")]
    [InlineData("""{ "ruleSetId": "a", "context": { "x": 1, "x": 2 } }""")]
    [InlineData("""{ "ruleSetId": "\uD800", "context": {} }""")]
    [InlineData("""{ "\uD800": 1 }""")]
    public async Task A_body_that_is_not_a_strict_json_object_is_invalid(string body)
    {
        using var api = new TestApi();

        var response = await api.PostAsync(Requests.Evaluations, body);

        var problem = response.AssertProblem(HttpStatusCode.BadRequest, "request-invalid");
        Assert.NotEmpty(problem.GetProperty("errors").EnumerateArray());
    }

    [Fact]
    public async Task Bytes_that_are_not_utf_8_are_invalid()
    {
        using var api = new TestApi();
        using var content = new ByteArrayContent(Encoding.Latin1.GetBytes("""{ "ruleSetId": "é" }"""));
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json");

        var response = await api.PostAsync(Requests.Evaluations, content);

        response.AssertProblem(HttpStatusCode.BadRequest, "request-invalid");
    }

    [Theory]
    [InlineData("text/plain")]
    [InlineData("application/x-www-form-urlencoded")]
    public async Task Another_content_type_is_unsupported(string contentType)
    {
        using var api = new TestApi();

        var response = await api.PostAsync(Requests.Evaluations, Requests.Spec, contentType);

        response.AssertProblem(HttpStatusCode.UnsupportedMediaType, "unsupported-media-type");
    }

    [Fact]
    public async Task Inline_expressions_can_be_disabled()
    {
        using var api = new TestApi().With("AllowInlineExpressions", "false");

        var response = await api.PostAsync(Requests.Evaluations, Requests.Inline(Requests.Guarantor));

        response.AssertProblem(HttpStatusCode.BadRequest, "inline-disabled");
        Assert.Equal(HttpStatusCode.OK, (await api.PostAsync(Requests.Evaluations, Requests.Spec)).Status);
    }

    [Theory]
    [InlineData("""{ "expression": { "kind": "rule", "rule": "loan.has-guarantor" }, "context": {} }""")]
    [InlineData("""{ "ruleSetId": "loan-eligibility", "contextSchema": "loan-application", "context": {} }""")]
    public async Task A_missing_or_misplaced_context_schema_is_reported_at_its_field(string body)
    {
        using var api = new TestApi();

        var response = await api.PostAsync(Requests.Evaluations, body);

        var problem = response.AssertProblem(HttpStatusCode.BadRequest, "request-invalid");
        var error = Assert.Single(problem.GetProperty("errors").EnumerateArray());
        Assert.Equal("contextSchema", error.GetProperty("location").GetString());
        Assert.Empty(api.Rules.Calls);
    }

    [Fact]
    public async Task An_inline_expression_with_an_unknown_context_schema_is_invalid()
    {
        using var api = new TestApi();

        var response = await api.PostAsync(
            Requests.Evaluations,
            $$"""{ "contextSchema": "no-such-schema", "expression": {{Requests.Guarantor}}, "context": {} }""");

        var problem = response.AssertProblem(HttpStatusCode.UnprocessableEntity, "expression-invalid");
        var error = Assert.Single(problem.GetProperty("errors").EnumerateArray());
        Assert.Equal("contextSchema", error.GetProperty("location").GetString());
        Assert.Equal("definition-invalid", error.GetProperty("code").GetString());
        Assert.Empty(api.Rules.Calls);
    }

    [Fact]
    public async Task A_field_the_schema_requires_is_checked_even_if_no_rule_reads_it()
    {
        using var api = new TestApi();

        var response = await api.PostAsync(
            Requests.Evaluations,
            Requests.Inline(Requests.Guarantor, """{ "applicant": { "age": 30, "countryCode": "BE" } }"""));

        var problem = response.AssertProblem(HttpStatusCode.BadRequest, "context-invalid");
        Assert.Equal(
            "amount",
            Assert.Single(problem.GetProperty("errors").EnumerateArray()).GetProperty("field").GetString());
        Assert.Empty(api.Rules.Calls);
    }

    [Fact]
    public async Task A_bad_context_names_each_field_and_the_rules_that_need_it_and_invokes_no_rule()
    {
        using var api = new TestApi();

        var response = await api.PostAsync(
            Requests.Evaluations,
            Requests.ForRuleSet("""{ "applicant": { "countryCode": "BE" }, "amount": 1 }"""));

        var problem = response.AssertProblem(HttpStatusCode.BadRequest, "context-invalid");
        var error = Assert.Single(problem.GetProperty("errors").EnumerateArray());
        Assert.Equal("applicant.age", error.GetProperty("field").GetString());
        Assert.Equal("is required", error.GetProperty("message").GetString());
        Assert.Contains(
            "applicant.minimum-age", error.GetProperty("ruleIds").EnumerateArray().Select(id => id.GetString()));
        Assert.Empty(api.Rules.Calls);
    }

    [Theory]
    [InlineData("""{ "ruleSetId": "loan-eligibility" }""")]
    [InlineData("""{ "ruleSetId": "loan-eligibility", "context": null }""")]
    public async Task A_missing_context_is_a_context_error(string body)
    {
        using var api = new TestApi();

        var response = await api.PostAsync(Requests.Evaluations, body);

        response.AssertProblem(HttpStatusCode.BadRequest, "context-invalid");
    }

    [Theory]
    [InlineData("""{ "ruleSetId": "unknown", "context": {} }""")]
    [InlineData("""{ "ruleSetId": "loan-eligibility", "ruleSetVersion": 4, "context": {} }""")]
    public async Task An_unknown_rule_set_or_version_is_not_found(string body)
    {
        using var api = new TestApi();

        var response = await api.PostAsync(Requests.Evaluations, body);

        response.AssertProblem(HttpStatusCode.NotFound, "ruleset-not-found");
    }

    [Fact]
    public async Task An_invalid_expression_lists_every_error()
    {
        using var api = new TestApi();

        var response = await api.PostAsync(
            Requests.Evaluations,
            Requests.Inline(
                """
                { "kind": "and", "children": [
                  { "kind": "rule", "order": 10, "rule": "no.such-rule" },
                  { "kind": "rule", "order": 10, "rule": "applicant.minimum-age", "parameters": { "minimumAge": -1 } },
                  { "kind": "not", "order": 30, "children": [] } ] }
                """));

        var problem = response.AssertProblem(HttpStatusCode.UnprocessableEntity, "expression-invalid");
        Assert.Equal(
            [
                "expression.children[0].rule",
                "expression.children[1].order",
                "expression.children[1].parameters",
                "expression.children[2].children",
            ],
            problem.GetProperty("errors").EnumerateArray()
                .Select(error => error.GetProperty("location").GetString())
                .Order(StringComparer.Ordinal));
        Assert.Empty(api.Rules.Calls);
    }

    [Fact]
    public async Task A_deeply_nested_expression_is_an_invalid_expression()
    {
        using var api = new TestApi();
        var expression = Requests.Guarantor;
        for (var i = 0; i < 40; i++)
        {
            expression = $$"""{ "kind": "not", "order": 1, "children": [ {{expression}} ] }""";
        }

        var response = await api.PostAsync(Requests.Evaluations, Requests.Inline(expression));

        response.AssertProblem(HttpStatusCode.UnprocessableEntity, "expression-invalid");
    }

    [Fact]
    public async Task A_body_of_exactly_the_limit_passes_and_one_byte_more_does_not()
    {
        var body = Requests.Spec;
        var size = Encoding.UTF8.GetByteCount(body);
        using var api = new TestApi().With("MaxRequestBodyBytes", size.ToString(System.Globalization.CultureInfo.InvariantCulture));

        var atLimit = await api.PostAsync(Requests.Evaluations, body);
        var over = await api.PostAsync(Requests.Evaluations, body + " ");

        Assert.Equal(HttpStatusCode.OK, atLimit.Status);
        over.AssertProblem(HttpStatusCode.RequestEntityTooLarge, "payload-too-large");
    }

    [Fact]
    public async Task The_default_limit_is_256_kilobytes()
    {
        using var api = new TestApi();

        var response = await api.PostAsync(Requests.Evaluations, new string(' ', 262145));

        response.AssertProblem(HttpStatusCode.RequestEntityTooLarge, "payload-too-large");
    }

    [Fact]
    public async Task A_large_body_without_a_declared_length_is_too_large()
    {
        using var api = new TestApi().With("MaxRequestBodyBytes", "1000");
        using var content = new UnknownLengthContent(5_000_000);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json");

        var response = await api.PostAsync(Requests.Evaluations, content);

        response.AssertProblem(HttpStatusCode.RequestEntityTooLarge, "payload-too-large");
    }

    [Fact]
    public async Task A_throwing_rule_is_a_500_that_names_the_rule_and_path_only()
    {
        using var api = new TestApi();
        api.Rules.Replacements["loan.has-guarantor"] =
            _ => throw new InvalidOperationException("SECRET-VALUE in the message");

        var response = await api.PostAsync(Requests.Evaluations, Requests.Spec);

        var problem = response.AssertProblem(HttpStatusCode.InternalServerError, "rule-failed");
        Assert.Equal("loan.has-guarantor", problem.GetProperty("ruleId").GetString());
        Assert.Equal("/20/20", problem.GetProperty("path").GetString());
        var evaluationId = problem.GetProperty("evaluationId").GetGuid();
        Assert.DoesNotContain("SECRET", response.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("Exception", response.Text, StringComparison.Ordinal);
        Assert.Equal(["loan.has-guarantor"], api.RuleErrors);

        var log = Assert.Single(api.Logs.Entries, entry => entry.Level >= LogLevel.Error);
        Assert.Contains(evaluationId.ToString(), log.Message, StringComparison.Ordinal);
        Assert.Contains("loan.has-guarantor", log.Message, StringComparison.Ordinal);
        Assert.Contains("/20/20", log.Message, StringComparison.Ordinal);
        Assert.Contains("System.InvalidOperationException", log.Message, StringComparison.Ordinal);
        Assert.Contains(nameof(ErrorTests), log.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(api.Logs.Entries, entry => entry.Message.Contains("SECRET", StringComparison.Ordinal));
    }

    [Fact]
    public async Task An_unexpected_error_is_a_500_without_details()
    {
        using var api = new TestApi();
        using var started = api.StartClient();
        api.Rules.FailLookups = new InvalidOperationException("SECRET-VALUE unexpected");

        var response = await api.PostAsync(Requests.Evaluations, Requests.Spec);

        response.AssertProblem(HttpStatusCode.InternalServerError, "internal-error");
        Assert.DoesNotContain("SECRET", response.Text, StringComparison.Ordinal);
        Assert.Contains(api.Logs.Entries, entry => entry.Level == LogLevel.Error);
        Assert.DoesNotContain(api.Logs.Entries, entry => entry.Message.Contains("SECRET", StringComparison.Ordinal));
        Assert.Empty(api.RuleErrors);
    }

    [Fact]
    public async Task A_cancelled_request_is_not_a_rule_failure()
    {
        using var api = new TestApi();
        var running = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        api.Rules.Replacements["applicant.minimum-age"] = async ct =>
        {
            running.SetResult();
            try
            {
                await Task.Delay(Timeout.Infinite, ct);
                return RuleOutcome.Satisfied();
            }
            catch (OperationCanceledException)
            {
                cancelled.SetResult();
                throw;
            }
        };
        using var client = api.StartClient();
        using var source = new CancellationTokenSource();
        using var content = new StringContent(Requests.Spec, Encoding.UTF8, "application/json");

        var request = client.PostAsync(Requests.Evaluations, content, source.Token);
        await running.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        await source.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request);
        await cancelled.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        await Task.Delay(500, TestContext.Current.CancellationToken);
        Assert.DoesNotContain(api.Logs.Entries, entry => entry.Level >= LogLevel.Error);
        Assert.Empty(api.RuleErrors);
    }

    private sealed class UnknownLengthContent(int bytes) : HttpContent
    {
        protected override async Task SerializeToStreamAsync(Stream stream, System.Net.TransportContext? context)
        {
            var chunk = new byte[4096];
            Array.Fill(chunk, (byte)' ');
            for (var sent = 0; sent < bytes; sent += chunk.Length)
            {
                await stream.WriteAsync(chunk);
            }
        }

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }
}
