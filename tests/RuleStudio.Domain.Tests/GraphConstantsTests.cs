namespace RuleStudio.Domain.Tests;

public sealed class GraphConstantsTests
{
    [Theory]
    [InlineData("ShortCircuit", true)]
    [InlineData("Full", true)]
    [InlineData("shortCircuit", false)]
    [InlineData("full", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Evaluation_modes_are_the_engine_names(string? value, bool valid) =>
        Assert.Equal(valid, EvaluationModes.IsValid(value));

    [Theory]
    [InlineData("and", true)]
    [InlineData("or", true)]
    [InlineData("xor", true)]
    [InlineData("not", true)]
    [InlineData("AND", false)]
    [InlineData("nand", false)]
    [InlineData("rule", false)]
    [InlineData(null, false)]
    public void Gate_operators_are_the_engine_group_kinds(string? value, bool valid) =>
        Assert.Equal(valid, GateOperators.IsValid(value));
}
