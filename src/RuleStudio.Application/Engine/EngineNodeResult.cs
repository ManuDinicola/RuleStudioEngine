namespace RuleStudio.Application.Engine;

/// <summary>The outcome of one node.</summary>
/// <param name="NodeId">Id of the node, when the expression gives it one.</param>
/// <param name="Result"><c>Satisfied</c>, <c>NotSatisfied</c> or <c>Skipped</c>.</param>
/// <param name="Reason">Reason given by a rule or condition. It can quote the context, so it is never logged.</param>
public sealed record EngineNodeResult(string? NodeId, string Result, string? Reason);
