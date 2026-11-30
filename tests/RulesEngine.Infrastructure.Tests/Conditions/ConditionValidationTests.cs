using RulesEngine.Application.Validation;
using RulesEngine.Domain;
using static RulesEngine.Infrastructure.Tests.Conditions.ConditionHarness;

namespace RulesEngine.Infrastructure.Tests.Conditions;

public sealed class ConditionValidationTests : IDisposable
{
    private readonly ConditionHarness _harness = new();

    public void Dispose() => _harness.Dispose();

    [Fact]
    public void A_valid_condition_builds_a_condition_node()
    {
        var validation = _harness.Validate(
            """
            { "kind": "condition", "id": "n-c", "order": 7, "condition": {
                "id": "applicant.is-adult", "version": 2, "match": "any",
                "clauses": [ { "field": "age", "operator": "gte", "value": 18 } ] } }
            """);

        Assert.Empty(validation.Errors);
        var node = Assert.IsType<ConditionNode>(validation.Root);
        Assert.Equal("applicant.is-adult", node.ConditionId);
        Assert.Equal(2, node.Version);
        Assert.Equal("n-c", node.Id);
        Assert.Equal("applicant.is-adult@2", node.Name);
    }

    [Theory]
    [InlineData("nope")]
    [InlineData("child.nope")]
    [InlineData("age.value")]
    [InlineData("child")]
    [InlineData("tags")]
    [InlineData("scores")]
    [InlineData("scores.a")]
    [InlineData("shape")]
    [InlineData("shape.radius")]
    [InlineData("")]
    [InlineData("child..age")]
    [InlineData(".age")]
    [InlineData("age.")]
    public void A_field_that_is_not_a_scalar_of_the_schema_is_unknown(string field)
    {
        // 'child' is an object that is never null: no operator applies to it, so it is not a field either.
        var op = field == "child" ? "isNull" : "eq";

        var error = SingleError(Node("all", Clause(field, op, "1")));

        Assert.Equal(ValidationCodes.ConditionFieldUnknown, error.Code);
        Assert.Equal("e.condition.clauses[0].field", error.Location);
        Assert.Equal("n-c", error.NodeId);
    }

    [Fact]
    public void An_unknown_field_names_the_schema()
    {
        var error = SingleError(Node("all", Clause("child.nope", "eq", "1")));

        Assert.Equal("'child.nope' is not a field of context schema 'typed'", error.Message);
    }

    [Fact]
    public void Arrays_are_not_addressable()
    {
        var error = SingleError(Node("all", Clause("tags", "eq", "\"a\"")));

        Assert.Equal("'tags' is an array; arrays cannot be used in a condition", error.Message);
    }

    [Theory]
    [InlineData("AGE", "1")]
    [InlineData("Child.Name", "\"a\"")]
    [InlineData("next.next.next.child.age", "1")]
    public void Field_segments_match_whatever_their_case_and_through_recursive_types(string field, string value) =>
        Assert.Empty(_harness.Validate(Node("all", Clause(field, "eq", value))).Errors);

    [Fact]
    public void A_path_deeper_than_the_limit_is_unknown()
    {
        var field = string.Join('.', Enumerable.Repeat("next", 40)) + ".age";

        Assert.Equal(ValidationCodes.ConditionFieldUnknown, SingleError(Node("all", Clause(field, "eq", "1"))).Code);
    }

    [Theory]
    [InlineData("age", "startsWith", "\"1\"")]
    [InlineData("age", "isTrue", null)]
    [InlineData("age", "before", "\"2020-01-01\"")]
    [InlineData("age", "like", "1")]
    [InlineData("age", "EQ", "1")]
    [InlineData("name", "gt", "\"a\"")]
    [InlineData("name", "between", """["a", "b"]""")]
    [InlineData("color", "startsWith", "\"R\"")]
    [InlineData("color", "contains", "\"R\"")]
    [InlineData("born", "eq", "\"2020-01-01\"")]
    [InlineData("born", "lt", "\"2020-01-01\"")]
    [InlineData("at", "in", """["2020-01-01T00:00:00Z"]""")]
    [InlineData("active", "eq", "true")]
    [InlineData("parent", "eq", "1")]
    public void An_operator_that_does_not_fit_the_field_type_is_invalid(string field, string op, string? value)
    {
        var error = SingleError(Node("all", Clause(field, op, value)));

        Assert.Equal(ValidationCodes.ConditionOperatorInvalid, error.Code);
        Assert.Equal("e.condition.clauses[0].operator", error.Location);
        Assert.Equal("n-c", error.NodeId);
    }

    [Fact]
    public void An_invalid_operator_lists_the_allowed_ones()
    {
        var error = SingleError(Node("all", Clause("maybeColor", "startsWith", "\"R\"")));

        Assert.Equal(
            "'startsWith' cannot be used on 'maybeColor' (enum); use one of eq, neq, in, notIn, isNull, isNotNull",
            error.Message);
    }

    [Theory]
    [InlineData("age")]
    [InlineData("name")]
    [InlineData("color")]
    [InlineData("born")]
    [InlineData("active")]
    [InlineData("child.age")]
    public void Null_checks_need_a_field_that_may_be_null_or_absent(string field)
    {
        Assert.Equal(
            ValidationCodes.ConditionOperatorInvalid, SingleError(Node("all", Clause(field, "isNull"))).Code);
        Assert.Equal(
            ValidationCodes.ConditionOperatorInvalid, SingleError(Node("all", Clause(field, "isNotNull"))).Code);
    }

    [Theory]
    [InlineData("maybeAge")]
    [InlineData("count")]
    [InlineData("nickname")]
    [InlineData("maybeColor")]
    [InlineData("died")]
    [InlineData("seen")]
    [InlineData("maybeActive")]
    [InlineData("parent")]
    [InlineData("parent.age")]
    [InlineData("next.age")]
    public void Null_checks_are_allowed_on_nullable_and_optional_fields_and_below_them(string field) =>
        Assert.Empty(_harness.Validate(
            Node("all", Clause(field, "isNull"), Clause(field, "isNotNull"))).Errors);

    [Theory]
    // Numbers.
    [InlineData("age", "eq", "\"18\"")]
    [InlineData("age", "eq", "null")]
    [InlineData("age", "eq", "true")]
    [InlineData("age", "gte", null)]
    [InlineData("age", "eq", "1e400")]
    [InlineData("age", "eq", "-79228162514264337593543950336")]
    [InlineData("age", "between", "[65, 18]")]
    [InlineData("age", "between", "[18]")]
    [InlineData("age", "between", "[1, 2, 3]")]
    [InlineData("age", "between", "[1, \"2\"]")]
    [InlineData("age", "between", "18")]
    [InlineData("age", "in", "[]")]
    [InlineData("age", "in", "18")]
    [InlineData("age", "notIn", "[1, \"2\"]")]
    [InlineData("age", "in", "[1, 1e400]")]
    // Strings.
    [InlineData("name", "eq", "1")]
    [InlineData("name", "contains", "null")]
    [InlineData("name", "in", "[]")]
    [InlineData("name", "notIn", "[\"a\", 1]")]
    [InlineData("name", "startsWith", null)]
    // Enums: only values of the enum, and never its null.
    [InlineData("color", "eq", "\"Purple\"")]
    [InlineData("color", "eq", "\"Blue\"")]
    [InlineData("color", "eq", "0")]
    [InlineData("maybeColor", "eq", "null")]
    [InlineData("maybeColor", "in", "[\"Red\", null]")]
    [InlineData("color", "in", "[]")]
    [InlineData("color", "notIn", "[\"Red\", \"Purple\"]")]
    // Dates.
    [InlineData("born", "before", "\"2020-1-1\"")]
    [InlineData("born", "before", "\"2020-02-30\"")]
    [InlineData("born", "before", "\"2020-01-01T00:00:00Z\"")]
    [InlineData("born", "before", "20200101")]
    [InlineData("born", "between", """["2020-12-31", "2020-01-01"]""")]
    [InlineData("born", "between", """["2020-01-01"]""")]
    // Date-times: an offset is required.
    [InlineData("at", "before", "\"2020-01-01T00:00:00\"")]
    [InlineData("at", "before", "\"2020-01-01\"")]
    [InlineData("at", "before", "\"yesterday\"")]
    [InlineData("at", "between", """["2020-01-01T01:00:00Z", "2020-01-01T01:30:00+01:00"]""")]
    // Operators without a value.
    [InlineData("active", "isTrue", "true")]
    [InlineData("active", "isFalse", "null")]
    [InlineData("nickname", "isNull", "null")]
    public void A_value_that_does_not_fit_the_operator_is_invalid(string field, string op, string? value)
    {
        var error = SingleError(Node("all", Clause(field, op, value)));

        Assert.Equal(ValidationCodes.ConditionValueInvalid, error.Code);
        Assert.Equal("e.condition.clauses[0].value", error.Location);
        Assert.Equal("n-c", error.NodeId);
    }

    [Theory]
    [InlineData("color", "eq", "\"green\"")]
    [InlineData("color", "in", "[\"deep-blue\", \"RED\"]")]
    [InlineData("at", "between", """["2020-01-01T01:00:00+01:00", "2020-01-01T00:00:00Z"]""")]
    [InlineData("age", "eq", "18.5")]
    [InlineData("age", "eq", "1e3")]
    [InlineData("name", "eq", "\"\"")]
    [InlineData("amount", "eq", "79228162514264337593543950335")]
    public void Values_at_the_edges_are_valid(string field, string op, string value) =>
        Assert.Empty(_harness.Validate(Node("all", Clause(field, op, value))).Errors);

    [Fact]
    public void Every_clause_is_reported()
    {
        var validation = _harness.Validate(Node(
            "all", Clause("nope", "eq", "1"), Clause("age", "like", "1"), Clause("age", "eq", "\"x\"")));

        Assert.Null(validation.Root);
        Assert.Equal(
            [
                ValidationCodes.ConditionFieldUnknown,
                ValidationCodes.ConditionOperatorInvalid,
                ValidationCodes.ConditionValueInvalid,
            ],
            validation.Errors.Select(error => error.Code));
        Assert.Equal(
            ["e.condition.clauses[0].field", "e.condition.clauses[1].operator", "e.condition.clauses[2].value"],
            validation.Errors.Select(error => error.Location));
    }

    [Theory]
    [InlineData("""{ "id": "Not-A-Slug", "version": 1, "match": "all", "clauses": [CLAUSE] }""", "e.condition.id")]
    [InlineData("""{ "id": "a..b", "version": 1, "match": "all", "clauses": [CLAUSE] }""", "e.condition.id")]
    [InlineData("""{ "id": "c", "version": 0, "match": "all", "clauses": [CLAUSE] }""", "e.condition.version")]
    [InlineData("""{ "id": "c", "version": -3, "match": "all", "clauses": [CLAUSE] }""", "e.condition.version")]
    [InlineData("""{ "id": "c", "version": 1, "match": "ALL", "clauses": [CLAUSE] }""", "e.condition.match")]
    [InlineData("""{ "id": "c", "version": 1, "match": "none", "clauses": [CLAUSE] }""", "e.condition.match")]
    [InlineData("""{ "id": "c", "version": 1, "match": "all", "clauses": [] }""", "e.condition.clauses")]
    public void The_condition_itself_must_be_valid(string condition, string location)
    {
        var node = $$"""
            { "kind": "condition", "id": "n-c", "condition": {{condition.Replace(
                "CLAUSE", Clause("age", "eq", "1"), StringComparison.Ordinal)}} }
            """;

        var error = SingleError(node);

        Assert.Equal(ValidationCodes.DefinitionInvalid, error.Code);
        Assert.Equal(location, error.Location);
        Assert.Equal("n-c", error.NodeId);
    }

    [Fact]
    public void Twenty_clauses_are_allowed_and_twenty_one_are_not()
    {
        string[] twenty = [.. Enumerable.Repeat(Clause("age", "eq", "1"), 20)];
        Assert.Empty(_harness.Validate(Node("all", twenty)).Errors);

        // Only the count is reported, so that a huge list cannot flood the errors.
        var error = SingleError(Node("all", [.. twenty, Clause("nope", "like", "\"x\"")]));
        Assert.Equal("e.condition.clauses", error.Location);
        Assert.Equal("a condition needs 1 to 20 clauses but has 21", error.Message);
    }

    [Fact]
    public void Without_a_schema_a_condition_is_never_built_and_the_caller_reports_the_schema()
    {
        var validation = _harness.Validate(Node("all", Clause("age", "gte", "18")), schema: null);

        Assert.Empty(validation.Errors);
        Assert.Null(validation.Root);
    }

    [Fact]
    public void A_condition_takes_part_in_the_node_id_check()
    {
        var validation = _harness.Validate($$"""
            { "kind": "and", "id": "n-c", "children": [
                { "kind": "condition", "id": "n-c", "order": 1, "condition": {
                    "id": "c", "version": 1, "match": "all", "clauses": [ {{Clause("age", "eq", "1")}} ] } },
                { "kind": "condition", "order": 2, "condition": {
                    "id": "c", "version": 1, "match": "all", "clauses": [ {{Clause("age", "eq", "2")}} ] } } ] }
            """);

        var error = Assert.Single(validation.Errors);
        Assert.Equal(ValidationCodes.NodeIdDuplicate, error.Code);
        Assert.Equal("e.children[0].id", error.Location);
    }

    private ValidationError SingleError(string node)
    {
        var validation = _harness.Validate(node);

        Assert.Null(validation.Root);
        return Assert.Single(validation.Errors);
    }
}
