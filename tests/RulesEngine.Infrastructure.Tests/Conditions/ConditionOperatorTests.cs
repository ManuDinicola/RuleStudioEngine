using RulesEngine.Domain;

namespace RulesEngine.Infrastructure.Tests.Conditions;

public sealed class ConditionOperatorTests : IDisposable
{
    private readonly ConditionHarness _harness = new();

    public void Dispose() => _harness.Dispose();

    [Theory]
    // Numbers (integer).
    [InlineData("maybeAge", "eq", "18", "18", true)]
    [InlineData("maybeAge", "eq", "18", "17", false)]
    [InlineData("maybeAge", "neq", "18", "17", true)]
    [InlineData("maybeAge", "neq", "18", "18", false)]
    [InlineData("maybeAge", "lt", "18", "17", true)]
    [InlineData("maybeAge", "lt", "18", "18", false)]
    [InlineData("maybeAge", "lte", "18", "18", true)]
    [InlineData("maybeAge", "lte", "18", "19", false)]
    [InlineData("maybeAge", "gt", "18", "19", true)]
    [InlineData("maybeAge", "gt", "18", "18", false)]
    [InlineData("maybeAge", "gte", "18", "18", true)]
    [InlineData("maybeAge", "gte", "18", "17", false)]
    [InlineData("maybeAge", "between", "[18, 65]", "18", true)]
    [InlineData("maybeAge", "between", "[18, 65]", "65", true)]
    [InlineData("maybeAge", "between", "[18, 65]", "17", false)]
    [InlineData("maybeAge", "between", "[18, 65]", "66", false)]
    [InlineData("maybeAge", "between", "[18, 18]", "18", true)]
    [InlineData("maybeAge", "in", "[1, 2]", "2", true)]
    [InlineData("maybeAge", "in", "[1, 2]", "3", false)]
    [InlineData("maybeAge", "notIn", "[1, 2]", "3", true)]
    [InlineData("maybeAge", "notIn", "[1, 2]", "2", false)]
    // Numbers (decimal): compared as decimals, whatever the notation.
    [InlineData("amount", "eq", "0.3", "0.30", true)]
    [InlineData("amount", "eq", "18", "1.8e1", true)]
    [InlineData("amount", "gt", "0.1", "0.1000000000000000000000000001", true)]
    [InlineData("amount", "in", "[0.5, 1.50]", "1.5", true)]
    [InlineData("amount", "lt", "79228162514264337593543950335", "-79228162514264337593543950335", true)]
    // Strings: case-insensitive and ordinal.
    [InlineData("nickname", "eq", "\"Ann\"", "\"ANN\"", true)]
    [InlineData("nickname", "eq", "\"Ann\"", "\"Anne\"", false)]
    [InlineData("nickname", "neq", "\"Ann\"", "\"Bob\"", true)]
    [InlineData("nickname", "neq", "\"Ann\"", "\"aNN\"", false)]
    [InlineData("nickname", "startsWith", "\"an\"", "\"Anna\"", true)]
    [InlineData("nickname", "startsWith", "\"an\"", "\"Bob\"", false)]
    [InlineData("nickname", "endsWith", "\"NA\"", "\"anna\"", true)]
    [InlineData("nickname", "endsWith", "\"NA\"", "\"Ann\"", false)]
    [InlineData("nickname", "contains", "\"nN\"", "\"anna\"", true)]
    [InlineData("nickname", "contains", "\"nN\"", "\"abc\"", false)]
    [InlineData("nickname", "in", """["a", "B"]""", "\"b\"", true)]
    [InlineData("nickname", "in", """["a", "B"]""", "\"c\"", false)]
    [InlineData("nickname", "notIn", """["a", "B"]""", "\"c\"", true)]
    [InlineData("nickname", "notIn", """["a", "B"]""", "\"b\"", false)]
    [InlineData("nickname", "eq", "\"i\"", "\"I\"", true)]
    [InlineData("nickname", "eq", "\"é\"", "\"É\"", true)]
    [InlineData("nickname", "eq", "\"ss\"", "\"ß\"", false)]
    // Enums: names compared case-insensitively.
    [InlineData("maybeColor", "eq", "\"Green\"", "\"green\"", true)]
    [InlineData("maybeColor", "eq", "\"Green\"", "\"Red\"", false)]
    [InlineData("maybeColor", "neq", "\"Green\"", "\"Red\"", true)]
    [InlineData("maybeColor", "neq", "\"Green\"", "\"GREEN\"", false)]
    [InlineData("maybeColor", "in", """["Red", "deep-blue"]""", "\"DEEP-BLUE\"", true)]
    [InlineData("maybeColor", "in", """["Red", "deep-blue"]""", "\"Green\"", false)]
    [InlineData("maybeColor", "notIn", """["Red", "deep-blue"]""", "\"Green\"", true)]
    [InlineData("maybeColor", "notIn", """["Red", "deep-blue"]""", "\"red\"", false)]
    // Dates.
    [InlineData("died", "before", "\"2020-01-01\"", "\"2019-12-31\"", true)]
    [InlineData("died", "before", "\"2020-01-01\"", "\"2020-01-01\"", false)]
    [InlineData("died", "after", "\"2020-01-01\"", "\"2020-01-02\"", true)]
    [InlineData("died", "after", "\"2020-01-01\"", "\"2020-01-01\"", false)]
    [InlineData("died", "onOrBefore", "\"2020-01-01\"", "\"2020-01-01\"", true)]
    [InlineData("died", "onOrBefore", "\"2020-01-01\"", "\"2020-01-02\"", false)]
    [InlineData("died", "onOrAfter", "\"2020-01-01\"", "\"2020-01-01\"", true)]
    [InlineData("died", "onOrAfter", "\"2020-01-01\"", "\"2019-12-31\"", false)]
    [InlineData("died", "between", """["2020-01-01", "2020-12-31"]""", "\"2020-01-01\"", true)]
    [InlineData("died", "between", """["2020-01-01", "2020-12-31"]""", "\"2020-12-31\"", true)]
    [InlineData("died", "between", """["2020-01-01", "2020-12-31"]""", "\"2021-01-01\"", false)]
    // Date-times: compared as instants, whatever the offsets.
    [InlineData("seen", "before", "\"2020-01-01T00:00:00Z\"", "\"2020-01-01T00:30:00+01:00\"", true)]
    [InlineData("seen", "before", "\"2020-01-01T00:00:00Z\"", "\"2020-01-01T00:00:00Z\"", false)]
    [InlineData("seen", "after", "\"2020-01-01T00:00:00+01:00\"", "\"2019-12-31T23:30:00Z\"", true)]
    [InlineData("seen", "after", "\"2020-01-01T00:00:00+01:00\"", "\"2019-12-31T22:30:00Z\"", false)]
    [InlineData("seen", "onOrBefore", "\"2020-01-01T01:00:00+01:00\"", "\"2020-01-01T00:00:00Z\"", true)]
    [InlineData("seen", "onOrBefore", "\"2020-01-01T01:00:00+01:00\"", "\"2020-01-01T00:00:01Z\"", false)]
    [InlineData("seen", "onOrAfter", "\"2020-01-01T00:00:00Z\"", "\"2019-12-31T19:00:00-05:00\"", true)]
    [InlineData("seen", "onOrAfter", "\"2020-01-01T00:00:00Z\"", "\"2019-12-31T18:59:59-05:00\"", false)]
    [InlineData(
        "seen", "between", """["2020-01-01T00:00:00Z", "2020-01-02T00:00:00Z"]""", "\"2020-01-02T01:00:00+01:00\"", true)]
    [InlineData(
        "seen", "between", """["2020-01-01T00:00:00Z", "2020-01-02T00:00:00Z"]""", "\"2020-01-02T00:00:01Z\"", false)]
    // A date-time without an offset in the context is read as UTC.
    [InlineData("local", "before", "\"2020-01-01T00:00:00Z\"", "\"2019-12-31T23:59:59\"", true)]
    [InlineData("local", "onOrAfter", "\"2020-01-01T01:00:00+01:00\"", "\"2020-01-01T00:00:00\"", true)]
    [InlineData("local", "after", "\"2020-01-01T00:00:00Z\"", "\"2020-01-01T00:00:00\"", false)]
    // Booleans.
    [InlineData("maybeActive", "isTrue", null, "true", true)]
    [InlineData("maybeActive", "isTrue", null, "false", false)]
    [InlineData("maybeActive", "isFalse", null, "false", true)]
    [InlineData("maybeActive", "isFalse", null, "true", false)]
    // Null checks, on nullable fields, an optional field and a nullable object.
    [InlineData("nickname", "isNull", null, "null", true)]
    [InlineData("nickname", "isNull", null, null, true)]
    [InlineData("nickname", "isNull", null, "\"x\"", false)]
    [InlineData("nickname", "isNotNull", null, "\"x\"", true)]
    [InlineData("nickname", "isNotNull", null, "null", false)]
    [InlineData("nickname", "isNotNull", null, null, false)]
    [InlineData("count", "isNull", null, null, true)]
    [InlineData("count", "isNotNull", null, "0", true)]
    [InlineData("parent", "isNull", null, "null", true)]
    [InlineData("parent", "isNotNull", null, """{ "age": 1, "name": "x" }""", true)]
    public async Task Each_operator_compares_the_context_value(
        string field, string op, string? value, string? contextValue, bool expected)
    {
        var entry = await _harness.EvaluateClauseAsync(field, op, value, contextValue);

        Assert.Equal(expected ? TraceResult.Satisfied : TraceResult.NotSatisfied, entry.Result);
    }

    [Theory]
    [InlineData("maybeAge", "eq", "18")]
    [InlineData("maybeAge", "neq", "18")]
    [InlineData("maybeAge", "lt", "18")]
    [InlineData("maybeAge", "lte", "18")]
    [InlineData("maybeAge", "gt", "18")]
    [InlineData("maybeAge", "gte", "18")]
    [InlineData("maybeAge", "between", "[1, 2]")]
    [InlineData("maybeAge", "in", "[1, 2]")]
    [InlineData("maybeAge", "notIn", "[1, 2]")]
    [InlineData("nickname", "eq", "\"a\"")]
    [InlineData("nickname", "neq", "\"a\"")]
    [InlineData("nickname", "startsWith", "\"\"")]
    [InlineData("nickname", "endsWith", "\"\"")]
    [InlineData("nickname", "contains", "\"\"")]
    [InlineData("nickname", "in", "[\"a\"]")]
    [InlineData("nickname", "notIn", "[\"a\"]")]
    [InlineData("maybeColor", "eq", "\"Red\"")]
    [InlineData("maybeColor", "neq", "\"Red\"")]
    [InlineData("maybeColor", "in", "[\"Red\"]")]
    [InlineData("maybeColor", "notIn", "[\"Red\"]")]
    [InlineData("died", "before", "\"2020-01-01\"")]
    [InlineData("died", "after", "\"2020-01-01\"")]
    [InlineData("died", "onOrBefore", "\"2020-01-01\"")]
    [InlineData("died", "onOrAfter", "\"2020-01-01\"")]
    [InlineData("died", "between", """["2020-01-01", "2020-01-02"]""")]
    [InlineData("seen", "before", "\"2020-01-01T00:00:00Z\"")]
    [InlineData("seen", "after", "\"2020-01-01T00:00:00Z\"")]
    [InlineData("seen", "onOrBefore", "\"2020-01-01T00:00:00Z\"")]
    [InlineData("seen", "onOrAfter", "\"2020-01-01T00:00:00Z\"")]
    [InlineData("seen", "between", """["2020-01-01T00:00:00Z", "2020-01-02T00:00:00Z"]""")]
    [InlineData("maybeActive", "isTrue", null)]
    [InlineData("maybeActive", "isFalse", null)]
    public async Task A_null_or_absent_value_makes_every_operator_but_the_null_checks_false(
        string field, string op, string? value)
    {
        var onNull = await _harness.EvaluateClauseAsync(field, op, value, "null");
        var onAbsent = await _harness.EvaluateClauseAsync(field, op, value, null);

        Assert.Equal(TraceResult.NotSatisfied, onNull.Result);
        Assert.Equal(TraceResult.NotSatisfied, onAbsent.Result);
    }

    [Theory]
    [InlineData("eq", "1")]
    [InlineData("neq", "1")]
    [InlineData("lt", "1")]
    [InlineData("gt", "1")]
    [InlineData("between", "[1, 2]")]
    [InlineData("in", "[1]")]
    [InlineData("notIn", "[1]")]
    public async Task A_context_number_outside_the_decimal_range_makes_the_clause_false(string op, string value)
    {
        var entry = await _harness.EvaluateClauseAsync("amount", op, value, "1e400");

        Assert.Equal(TraceResult.NotSatisfied, entry.Result);
    }

    [Theory]
    [InlineData("""{ "parent": null }""", "isNull", true)]
    [InlineData("""{ "parent": null }""", "isNotNull", false)]
    [InlineData("""{ "parent": null }""", "gte", false)]
    [InlineData("""{ "parent": null }""", "neq", false)]
    [InlineData("{}", "isNull", true)]
    [InlineData("{}", "lt", false)]
    [InlineData("""{ "parent": { "age": 30, "name": "x" } }""", "gte", true)]
    [InlineData("""{ "parent": { "age": 30, "name": "x" } }""", "isNull", false)]
    public async Task A_null_parent_object_makes_its_fields_null(string context, string op, bool expected)
    {
        var value = op.StartsWith("is", StringComparison.Ordinal) ? null : "18";

        var entry = await _harness.EvaluateAsync(
            ConditionHarness.Node("all", ConditionHarness.Clause("parent.age", op, value)), context);

        Assert.Equal(expected ? TraceResult.Satisfied : TraceResult.NotSatisfied, entry.Result);
    }

    [Fact]
    public async Task Fields_are_found_in_the_context_whatever_their_case()
    {
        var entry = await _harness.EvaluateAsync(
            ConditionHarness.Node("all", ConditionHarness.Clause("Child.AGE", "eq", "4")),
            """{ "CHILD": { "Age": 4 } }""");

        Assert.Equal(TraceResult.Satisfied, entry.Result);
    }

    [Fact]
    public async Task A_recursive_field_is_read_through_every_level()
    {
        var entry = await _harness.EvaluateAsync(
            ConditionHarness.Node("all", ConditionHarness.Clause("next.next.age", "eq", "3")),
            """{ "age": 1, "next": { "age": 2, "next": { "age": 3 } } }""");

        Assert.Equal(TraceResult.Satisfied, entry.Result);
    }

    [Theory]
    [InlineData("all", "20", "25", true)]
    [InlineData("all", "20", "15", false)]
    [InlineData("all", "10", "15", false)]
    [InlineData("any", "10", "25", true)]
    [InlineData("any", "20", "15", true)]
    [InlineData("any", "10", "5", false)]
    public async Task Match_combines_the_clauses(string match, string age, string count, bool expected)
    {
        var entry = await _harness.EvaluateAsync(
            ConditionHarness.Node(
                match,
                ConditionHarness.Clause("age", "gte", "18"),
                ConditionHarness.Clause("count", "gte", "18")),
            $$"""{ "age": {{age}}, "count": {{count}} }""");

        Assert.Equal(expected ? TraceResult.Satisfied : TraceResult.NotSatisfied, entry.Result);
    }
}
