using System.Text.Json;
using RuleStudio.Domain;

namespace RuleStudio.Application.TestRuns;

/// <summary>What to run: the canvas as it is, saved or not, on a context.</summary>
/// <param name="Graph">The canvas graph.</param>
/// <param name="Context">The context. It may hold personal data: never log or audit it.</param>
public sealed record TestRunRequest(CanvasGraph? Graph, JsonElement Context);
