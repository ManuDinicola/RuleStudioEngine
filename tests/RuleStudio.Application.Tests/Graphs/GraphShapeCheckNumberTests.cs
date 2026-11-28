using RuleStudio.Application.Graphs;
using static RuleStudio.Application.Tests.Graphs.TestGraphs;

namespace RuleStudio.Application.Tests.Graphs;

// PostgreSQL jsonb cannot store numbers of any size (1e200000 overflows), and writes the others out in full.
public sealed class GraphShapeCheckNumberTests
{
    private const string TooLong = "contains a number with more than 100 digits before or after the decimal point";

    [Theory]
    [InlineData("0")]
    [InlineData("-0.0")]
    [InlineData("1e99")]
    [InlineData("1E+99")]
    [InlineData("1.5e-98")]
    [InlineData("12.5e1")]
    [InlineData("79228162514264337593543950335")]
    public void Numbers_of_ordinary_size_are_accepted(string number) => Assert.Empty(Check(number));

    [Theory]
    [InlineData("1e100")]
    [InlineData("1e200000")]
    [InlineData("1e-101")]
    [InlineData("1e-200000")]
    [InlineData("1e99999999999999999999")]
    [InlineData("-1e-99999999999999999999")]
    public void Huge_and_tiny_numbers_are_reported(string number) =>
        Assert.Equal($"nodes[1].parameters: {TooLong}", Assert.Single(Check(number)).Message);

    [Theory]
    [InlineData(100, 0, true)]
    [InlineData(101, 0, false)]
    [InlineData(1, 100, true)]
    [InlineData(1, 101, false)]
    public void The_limit_counts_the_digits_on_each_side_of_the_point(int before, int after, bool accepted)
    {
        var number = new string('9', before) + (after == 0 ? "" : "." + new string('9', after));

        Assert.Equal(accepted, Check(number).Count == 0);
    }

    private static IReadOnlyList<Problem> Check(string number)
    {
        var parameters = System.Text.Json.JsonElement.Parse($$"""{ "a": [ { "n": {{number}} } ] }""");
        return GraphShapeCheck.Check(Graph([Decision(), Rule("r") with { Parameters = parameters }], [Edge("r", "decision")]));
    }
}
