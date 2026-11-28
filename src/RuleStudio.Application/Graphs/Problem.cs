namespace RuleStudio.Application.Graphs;

/// <summary>A problem found in a canvas graph or in the rules it uses (SPEC 2 section 6.8).</summary>
/// <param name="Code">One of <see cref="ProblemCodes"/>, or an engine validation code.</param>
/// <param name="Severity">One of <see cref="ProblemSeverities"/>.</param>
/// <param name="NodeId">The node the problem is about, when there is one.</param>
/// <param name="Message">What is wrong, in English.</param>
public sealed record Problem(string Code, string Severity, string? NodeId, string Message);
