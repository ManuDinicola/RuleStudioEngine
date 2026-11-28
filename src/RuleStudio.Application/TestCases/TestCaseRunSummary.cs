namespace RuleStudio.Application.TestCases;

/// <summary>The result of running test cases.</summary>
/// <param name="Passed">How many gave the expected decision.</param>
/// <param name="Failed">How many did not, or gave none.</param>
/// <param name="Results">One result per case, in the order the cases were given.</param>
public sealed record TestCaseRunSummary(int Passed, int Failed, IReadOnlyList<TestCaseRunResult> Results);
