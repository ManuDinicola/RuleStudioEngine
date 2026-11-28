namespace RuleStudio.Application.TestRuns;

/// <summary>The result of a test run (SPEC 2 section 11).</summary>
/// <param name="Decision">The decision; <see langword="null"/> when a rule failed.</param>
/// <param name="DurationMs">How long the engine took; <see langword="null"/> when a rule failed.</param>
/// <param name="Nodes">
/// The decision node, then the nodes in the order the engine lists them. When a rule failed, only its node.
/// </param>
public sealed record TestRunOutcome(bool? Decision, double? DurationMs, IReadOnlyList<TestRunNode> Nodes);
