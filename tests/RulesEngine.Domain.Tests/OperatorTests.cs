using RulesEngine.Domain;

namespace RulesEngine.Domain.Tests;

public sealed class OperatorTests
{
    [Theory]
    [InlineData(LogicalOperator.And, "FF", false)]
    [InlineData(LogicalOperator.And, "FT", false)]
    [InlineData(LogicalOperator.And, "TF", false)]
    [InlineData(LogicalOperator.And, "TT", true)]
    [InlineData(LogicalOperator.Or, "FF", false)]
    [InlineData(LogicalOperator.Or, "FT", true)]
    [InlineData(LogicalOperator.Or, "TF", true)]
    [InlineData(LogicalOperator.Or, "TT", true)]
    [InlineData(LogicalOperator.Xor, "FF", false)]
    [InlineData(LogicalOperator.Xor, "FT", true)]
    [InlineData(LogicalOperator.Xor, "TF", true)]
    [InlineData(LogicalOperator.Xor, "TT", false)]
    [InlineData(LogicalOperator.Not, "F", true)]
    [InlineData(LogicalOperator.Not, "T", false)]
    public async Task Operator_truth_table(LogicalOperator op, string values, bool expected)
    {
        var (root, spy) = Evaluate.Leaves(op, values);

        var result = await Evaluate.Full(root, spy);

        Assert.Equal(expected, result.Decision);
    }

    [Theory]
    [InlineData("FFF", false)]
    [InlineData("FFT", true)]
    [InlineData("FTF", true)]
    [InlineData("FTT", false)]
    [InlineData("TFF", true)]
    [InlineData("TFT", false)]
    [InlineData("TTF", false)]
    [InlineData("TTT", false)]
    public async Task Xor_with_three_children_is_true_only_when_exactly_one_is_true(string values, bool expected)
    {
        var (root, spy) = Evaluate.Leaves(LogicalOperator.Xor, values);

        var result = await Evaluate.Full(root, spy);

        Assert.Equal(expected, result.Decision);
    }
}
