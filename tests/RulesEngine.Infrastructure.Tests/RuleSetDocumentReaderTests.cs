using System.Text;
using RulesEngine.Application.Definitions;
using RulesEngine.Application.Validation;
using RulesEngine.Domain;
using RulesEngine.Infrastructure.Json;

namespace RulesEngine.Infrastructure.Tests;

public sealed class RuleSetDocumentReaderTests
{
    private const string Expression = """{ "kind": "rule", "rule": "loan.has-guarantor" }""";

    private const string Schema = """
        "contextSchema": "loan-application"
        """;

    [Fact]
    public void The_spec_sample_reads_without_errors()
    {
        var (document, errors) = Read(SampleRuleSet.Json);

        Assert.Empty(errors);
        Assert.NotNull(document);
        Assert.Equal("loan-eligibility", document.Id);
        Assert.Equal(3, document.Version);
        Assert.Equal("Can the applicant get a consumer loan?", document.Description);
        Assert.Equal(EvaluationMode.ShortCircuit, document.Mode);
        Assert.Equal("loan-application", document.ContextSchema);
        var root = Assert.IsType<GroupDefinition>(document.Expression);
        Assert.Equal("expression", root.Location);
        Assert.Equal(3, root.Children!.Count);
    }

    [Fact]
    public void Description_and_evaluation_mode_are_optional()
    {
        var (document, errors) = Read($$"""{ "id": "x", "version": 1, {{Schema}}, "expression": {{Expression}} }""");

        Assert.Empty(errors);
        Assert.Null(document!.Description);
        Assert.Equal(EvaluationMode.ShortCircuit, document.Mode);
    }

    [Fact]
    public void Full_mode_is_read()
    {
        var (document, _) = Read(
            $$"""{ "id": "x", "version": 1, "evaluationMode": "Full", {{Schema}}, "expression": {{Expression}} }""");

        Assert.Equal(EvaluationMode.Full, document!.Mode);
    }

    [Theory]
    [InlineData("\"version\": 1", "id", "is required")]
    [InlineData("\"id\": \" \", \"version\": 1", "id", "must be a non-empty string")]
    [InlineData("\"id\": 5, \"version\": 1", "id", "must be a non-empty string")]
    [InlineData("\"id\": \"x\"", "version", "is required")]
    [InlineData("\"id\": \"x\", \"version\": 0", "version", "must be a whole number of at least 1")]
    [InlineData("\"id\": \"x\", \"version\": \"1\"", "version", "must be a whole number of at least 1")]
    [InlineData("\"id\": \"x\", \"version\": 1.5", "version", "must be a whole number of at least 1")]
    [InlineData("\"id\": \"x\", \"version\": 1, \"description\": 5", "description", "must be a string")]
    [InlineData("\"id\": \"x\", \"version\": 1, \"evaluationMode\": \"full\"", "evaluationMode", "must be 'ShortCircuit' or 'Full'")]
    [InlineData("\"id\": \"x\", \"version\": 1, \"evaluationMode\": \"1\"", "evaluationMode", "must be 'ShortCircuit' or 'Full'")]
    [InlineData("\"id\": \"x\", \"version\": 1, \"evaluationMode\": null", "evaluationMode", "must be 'ShortCircuit' or 'Full'")]
    [InlineData("\"id\": \"x\", \"version\": 1, \"mode\": \"Full\"", "mode", "is not a known field")]
    [InlineData("\"id\": \"x\", \"id\": \"y\", \"version\": 1", "id", "appears more than once")]
    public void A_header_error_is_reported(string header, string location, string message)
    {
        var (_, errors) = Read($$"""{ {{header}}, {{Schema}}, "expression": {{Expression}} }""");

        Assert.Equal(new ValidationError(location, message), Assert.Single(errors));
    }

    [Theory]
    [InlineData("", "is required")]
    [InlineData("\"contextSchema\": null,", "must be a non-empty string")]
    [InlineData("\"contextSchema\": \" \",", "must be a non-empty string")]
    [InlineData("\"contextSchema\": 5,", "must be a non-empty string")]
    public void A_context_schema_is_required_as_a_non_empty_string(string member, string message)
    {
        var (document, errors) = Read($$"""{ "id": "x", "version": 1, {{member}} "expression": {{Expression}} }""");

        Assert.Null(document!.ContextSchema);
        Assert.Equal(new ValidationError("contextSchema", message), Assert.Single(errors));
    }

    [Fact]
    public void Header_and_expression_errors_are_reported_together()
    {
        var (_, errors) = Read("""{ "version": 0, "expression": { "kind": "rule" } }""");

        Assert.Equal(["id", "version", "contextSchema", "expression.rule"], errors.Select(error => error.Location));
    }

    [Fact]
    public void A_missing_expression_is_an_error()
    {
        var (document, errors) = Read($$"""{ "id": "x", "version": 1, {{Schema}} }""");

        Assert.Null(document!.Expression);
        Assert.Equal(new ValidationError("expression", "is required"), Assert.Single(errors));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("""{ "id": "x", } """)]
    [InlineData("""{ /* comment */ "id": "x" }""")]
    public void A_file_that_is_not_a_plain_json_object_is_one_error(string content)
    {
        var (document, errors) = Read(content);

        Assert.Null(document);
        Assert.Equal("", Assert.Single(errors).Location);
    }

    [Fact]
    public void A_syntax_error_reports_its_line_and_position()
    {
        var (_, errors) = Read("{\n  \"id\": oops\n}");

        Assert.Contains("line 2, position 9", Assert.Single(errors).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_byte_order_mark_is_accepted()
    {
        byte[] bytes = [.. Encoding.UTF8.Preamble, .. Encoding.UTF8.GetBytes(SampleRuleSet.Json)];

        var (document, errors) = Read(bytes);

        Assert.Empty(errors);
        Assert.Equal("loan-eligibility", document!.Id);
    }

    [Fact]
    public void Text_in_another_encoding_is_an_error()
    {
        var latin1 = Encoding.Latin1.GetBytes($$"""{ "id": "é", "version": 1, "expression": {{Expression}} }""");

        var (document, errors) = Read(latin1);

        Assert.Null(document);
        Assert.Equal(new ValidationError("", "is not valid UTF-8"), Assert.Single(errors));
    }

    [Fact]
    public void A_string_that_cannot_be_decoded_is_an_error_not_an_exception()
    {
        var (document, errors) = Read($$"""{ "id": "\uD800", "version": 1, "expression": {{Expression}} }""");

        Assert.Null(document);
        Assert.Single(errors);
    }

    [Theory]
    [InlineData(300)]
    [InlineData(100_000)]
    public void A_document_nested_beyond_the_parser_limit_is_an_error(int levels)
    {
        var (document, errors) = Read(new string('[', levels) + new string(']', levels));

        Assert.Null(document);
        Assert.Single(errors);
    }

    private static (RuleSetDocument? Document, List<ValidationError> Errors) Read(string content) =>
        Read(Encoding.UTF8.GetBytes(content));

    private static (RuleSetDocument? Document, List<ValidationError> Errors) Read(byte[] content)
    {
        var errors = new List<ValidationError>();
        return (RuleSetDocumentReader.Read(content, new JsonExpressionReader(), errors), errors);
    }
}
