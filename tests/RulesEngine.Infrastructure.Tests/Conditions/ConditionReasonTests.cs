using RulesEngine.Domain;

namespace RulesEngine.Infrastructure.Tests.Conditions;

/// <summary>
/// The wording of generated reasons, per operator: <c>&lt;field&gt; = &lt;value&gt;, expected &lt;expectation&gt;</c>.
/// Values are written as JSON. A missing value is <c>&lt;field&gt; is absent</c>; a JSON null is <c>= null</c>; an
/// object is <c>{...}</c>.
/// </summary>
public sealed class ConditionReasonTests : IDisposable
{
    private readonly ConditionHarness _harness = new();

    public void Dispose() => _harness.Dispose();

    [Theory]
    [InlineData("maybeAge", "eq", "18", "16", "maybeAge = 16, expected = 18")]
    [InlineData("maybeAge", "neq", "18", "18", "maybeAge = 18, expected != 18")]
    [InlineData("maybeAge", "lt", "18", "20", "maybeAge = 20, expected < 18")]
    [InlineData("maybeAge", "lte", "18", "20", "maybeAge = 20, expected <= 18")]
    [InlineData("maybeAge", "gt", "18", "16", "maybeAge = 16, expected > 18")]
    [InlineData("maybeAge", "gte", "18", "16", "maybeAge = 16, expected >= 18")]
    [InlineData("maybeAge", "between", "[18,65]", "16", "maybeAge = 16, expected between 18 and 65")]
    [InlineData("maybeAge", "in", "[1,2.50]", "16", "maybeAge = 16, expected in [1, 2.50]")]
    [InlineData("maybeAge", "notIn", "[1, 2]", "2", "maybeAge = 2, expected not in [1, 2]")]
    [InlineData("nickname", "eq", "\"Ann\"", "\"Bob\"", "nickname = \"Bob\", expected = \"Ann\"")]
    [InlineData("nickname", "startsWith", "\"an\"", "\"Bob\"", "nickname = \"Bob\", expected starts with \"an\"")]
    [InlineData("nickname", "endsWith", "\"an\"", "\"Bob\"", "nickname = \"Bob\", expected ends with \"an\"")]
    [InlineData("nickname", "contains", "\"an\"", "\"Bob\"", "nickname = \"Bob\", expected contains \"an\"")]
    [InlineData("nickname", "in", """["a","b"]""", "\"c\"", "nickname = \"c\", expected in [\"a\", \"b\"]")]
    [InlineData("maybeColor", "notIn", """["Red"]""", "\"Red\"", "maybeColor = \"Red\", expected not in [\"Red\"]")]
    [InlineData("died", "before", "\"2020-01-01\"", "\"2021-05-06\"", "died = \"2021-05-06\", expected before \"2020-01-01\"")]
    [InlineData("died", "after", "\"2020-01-01\"", "\"2019-05-06\"", "died = \"2019-05-06\", expected after \"2020-01-01\"")]
    [InlineData(
        "died", "onOrBefore", "\"2020-01-01\"", "\"2021-05-06\"", "died = \"2021-05-06\", expected on or before \"2020-01-01\"")]
    [InlineData(
        "died", "onOrAfter", "\"2020-01-01\"", "\"2019-05-06\"", "died = \"2019-05-06\", expected on or after \"2020-01-01\"")]
    [InlineData(
        "seen",
        "between",
        """["2020-01-01T00:00:00Z","2020-01-02T00:00:00+01:00"]""",
        "\"2019-01-01T00:00:00Z\"",
        "seen = \"2019-01-01T00:00:00Z\", expected between \"2020-01-01T00:00:00Z\" and \"2020-01-02T00:00:00+01:00\"")]
    [InlineData("maybeActive", "isTrue", null, "false", "maybeActive = false, expected true")]
    [InlineData("maybeActive", "isFalse", null, "true", "maybeActive = true, expected false")]
    [InlineData("nickname", "isNull", null, "\"x\"", "nickname = \"x\", expected null")]
    [InlineData("nickname", "isNotNull", null, "null", "nickname = null, expected not null")]
    [InlineData("nickname", "isNotNull", null, null, "nickname is absent, expected not null")]
    [InlineData("maybeAge", "gte", "18", null, "maybeAge is absent, expected >= 18")]
    [InlineData("parent", "isNull", null, """{ "age": 1, "name": "x" }""", "parent = {...}, expected null")]
    public async Task Each_operator_has_its_wording(
        string field, string op, string? value, string? contextValue, string reason)
    {
        var entry = await _harness.EvaluateClauseAsync(field, op, value, contextValue);

        Assert.Equal(TraceResult.NotSatisfied, entry.Result);
        Assert.Equal(reason, entry.Reason);
    }

    [Fact]
    public async Task A_satisfied_clause_has_the_same_wording()
    {
        var entry = await _harness.EvaluateClauseAsync("maybeAge", "gte", "18", "20");

        Assert.Equal("maybeAge = 20, expected >= 18", entry.Reason);
    }

    [Fact]
    public async Task The_field_is_written_as_in_the_clause_and_a_null_parent_makes_it_absent()
    {
        var entry = await _harness.EvaluateAsync(
            ConditionHarness.Node("all", ConditionHarness.Clause("Parent.Age", "gte", "18")),
            """{ "parent": null }""");

        Assert.Equal("Parent.Age is absent, expected >= 18", entry.Reason);
    }

    [Theory]
    [InlineData("all", "20", "25", "age = 20, expected >= 18; count = 25, expected >= 18")]
    [InlineData("all", "20", "5", "count = 5, expected >= 18")]
    [InlineData("all", "10", "5", "age = 10, expected >= 18; count = 5, expected >= 18")]
    [InlineData("any", "10", "25", "age = 10, expected >= 18; count = 25, expected >= 18")]
    [InlineData("any", "10", "5", "age = 10, expected >= 18; count = 5, expected >= 18")]
    public async Task Any_lists_every_clause_and_a_false_all_lists_the_failing_clauses(
        string match, string age, string count, string reason)
    {
        var entry = await _harness.EvaluateAsync(
            ConditionHarness.Node(
                match,
                ConditionHarness.Clause("age", "gte", "18"),
                ConditionHarness.Clause("count", "gte", "18")),
            $$"""{ "age": {{age}}, "count": {{count}} }""");

        Assert.Equal(reason, entry.Reason);
    }
}
