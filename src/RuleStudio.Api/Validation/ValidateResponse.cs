using RuleStudio.Application.Graphs;

namespace RuleStudio.Api.Validation;

/// <summary>The problems of a graph; none when it is ready.</summary>
internal sealed record ValidateResponse(IReadOnlyList<Problem> Problems);
