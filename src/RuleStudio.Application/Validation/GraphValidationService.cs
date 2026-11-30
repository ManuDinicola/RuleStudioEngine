using System.Diagnostics;
using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using RuleStudio.Application.Conditions;
using RuleStudio.Application.Engine;
using RuleStudio.Application.Graphs;
using RuleStudio.Application.Ports;
using RuleStudio.Application.RuleSets;
using RuleStudio.Application.TestCases;
using RuleStudio.Domain;

namespace RuleStudio.Application.Validation;

/// <summary>All problems of a canvas graph (SPEC 2 section 6.8): Studio's, the engine's and the warnings.</summary>
public sealed partial class GraphValidationService(
    IRuleSetStore ruleSets,
    IConditionStore conditions,
    ITestCaseStore testCases,
    IEngineClient engine,
    ValidationMetrics metrics)
{
    // The engine takes at most 200 nodes in an expression: one gate over this many leaves.
    private const int LeavesPerRequest = 199;

    /// <summary>
    /// Validates a graph sent for a rule set. A malformed graph, or one for another context schema, is refused. Its
    /// strings must have been checked for clean text.
    /// </summary>
    public async Task<RuleSetResult<IReadOnlyList<Problem>>> ValidateDraftAsync(
        string id, CanvasGraph graph, CancellationToken ct)
    {
        var (ruleSet, refusal) = await GraphRequest
            .CheckAsync<IReadOnlyList<Problem>>(ruleSets, id, graph, ct)
            .ConfigureAwait(false);
        return refusal ?? new RuleSetResult<IReadOnlyList<Problem>>(
            await ValidateAsync(ruleSet!, graph, ct).ConfigureAwait(false), RuleSetError.None);
    }

    /// <summary>
    /// The structural errors, then the errors of the rules (from the engine, for as much of the graph as an expression
    /// can be made of), then the warnings. A malformed graph gives only its shape problems.
    /// </summary>
    /// <exception cref="EngineUnavailableException">The engine cannot check the rules.</exception>
    /// <exception cref="EngineRequestTooLargeException">The expression is over the engine's size limit.</exception>
    public async Task<IReadOnlyList<Problem>> ValidateAsync(RuleSet ruleSet, CanvasGraph graph, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(ruleSet);
        ArgumentNullException.ThrowIfNull(graph);
        var started = Stopwatch.GetTimestamp();
        var problems = await FindProblemsAsync(ruleSet, graph, ct).ConfigureAwait(false);
        metrics.Validated(Stopwatch.GetElapsedTime(started));
        return problems;
    }

    private async Task<IReadOnlyList<Problem>> FindProblemsAsync(
        RuleSet ruleSet, CanvasGraph graph, CancellationToken ct)
    {
        var shape = GraphShapeCheck.Check(graph);
        if (shape.Count > 0)
        {
            return shape;
        }

        var pinned = await PinnedConditions.LoadAsync(conditions, graph, ct).ConfigureAwait(false);
        var map = new GraphMap(graph);
        var problems = new List<Problem>(StructuralValidator.Validate(map));

        // The connected tree as a whole when it can be built; every leaf that is not in it, on its own.
        var build = ExpressionBuilder.Build(graph, pinned.Find);
        problems.AddRange(build.Problems);
        if (build.Expression is { } expression)
        {
            var found = await AskEngineAsync(ruleSet, graph, expression, ct).ConfigureAwait(false);
            // A problem that names its node is shown on it; one that does not needs its place.
            problems.AddRange(found.Select(problem => problem.NodeId is null ? problem : WithoutPlace(problem)));
        }

        var attached = map.Attached();
        var rest = graph.Nodes.Where((node, index) =>
            node.Type is GraphNodeTypes.Condition or GraphNodeTypes.CodeRule
            && (build.Expression is null || !attached[index]));
        problems.AddRange(await CheckLeavesAsync(ruleSet, graph, [.. rest], pinned, ct).ConfigureAwait(false));
        problems.AddRange(await WarningsAsync(ruleSet, graph, pinned, ct).ConfigureAwait(false));

        // A problem can be found by more than one of the checks.
        return [.. problems.Distinct()];
    }

    private Task<IReadOnlyList<Problem>> AskEngineAsync(
        RuleSet ruleSet, CanvasGraph graph, JsonNode expression, CancellationToken ct) =>
        engine.ValidateAsync(
            new EngineRuleSetDefinition(ruleSet.Id, 1, ruleSet.ContextSchema, graph.EvaluationMode, expression), ct);

    // Leaves are put together under an AND, so that many of them take few requests.
    private async Task<IReadOnlyList<Problem>> CheckLeavesAsync(
        RuleSet ruleSet,
        CanvasGraph graph,
        IReadOnlyList<GraphNode> leaves,
        PinnedConditions pinned,
        CancellationToken ct)
    {
        var problems = new List<Problem>();
        var built = new List<JsonNode>(leaves.Count);
        var decision = graph.Nodes.Single(node => node.Type == GraphNodeTypes.Decision);
        foreach (var leaf in leaves)
        {
            // The leaf alone on the decision, so that it is built and checked as in a whole graph.
            var alone = graph with
            {
                Nodes = [decision, leaf],
                Edges = [new GraphEdge("e", leaf.Id, decision.Id, null)],
            };
            var build = ExpressionBuilder.Build(alone, pinned.Find);
            problems.AddRange(build.Problems);
            if (build.Expression is { } expression)
            {
                built.Add(expression);
            }
        }

        foreach (var chunk in built.Chunk(LeavesPerRequest))
        {
            var found = await AskEngineAsync(ruleSet, graph, Together(chunk), ct).ConfigureAwait(false);
            // The place of a leaf checked on its own is in an expression made up here, so it never says anything.
            problems.AddRange(found.Select(WithoutPlace));
        }

        return problems;
    }

    private static JsonNode Together(JsonNode[] leaves)
    {
        if (leaves.Length == 1)
        {
            return leaves[0];
        }

        for (var i = 0; i < leaves.Length; i++)
        {
            leaves[i]["order"] = (i + 1) * 10;
        }

        return new JsonObject { ["kind"] = GateOperators.And, ["children"] = new JsonArray(leaves) };
    }

    private static Problem WithoutPlace(Problem problem) =>
        problem with { Message = PlaceOfNode().Replace(problem.Message, string.Empty) };

    // The engine's messages start with the place in the expression, which means nothing on the canvas. Only the place
    // inside the node is kept.
    [GeneratedRegex(@"^expression(\.children\[\d+\])*(\.|: )?")]
    private static partial Regex PlaceOfNode();

    private async Task<IReadOnlyList<Problem>> WarningsAsync(
        RuleSet ruleSet, CanvasGraph graph, PinnedConditions pinned, CancellationToken ct)
    {
        var deprecated = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (graph.Nodes.Any(node => node.Type == GraphNodeTypes.CodeRule))
        {
            var rules = await engine.GetCodeRulesAsync(ct).ConfigureAwait(false);
            deprecated.UnionWith(rules.Where(rule => rule.Deprecated).Select(rule => rule.Id));
        }

        var warnings = new List<Problem>();
        foreach (var node in graph.Nodes)
        {
            if (node.Type == GraphNodeTypes.CodeRule && deprecated.Contains(node.Rule!))
            {
                warnings.Add(Warning(
                    ProblemCodes.RuleDeprecated, node.Id, $"The code rule '{node.Rule}' is deprecated."));
            }
            else if (node.Type == GraphNodeTypes.Condition && pinned.NewerVersion(node.Condition!) is { } newer)
            {
                warnings.Add(Warning(
                    ProblemCodes.ConditionOutdated,
                    node.Id,
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"Version {newer} of condition '{node.Condition!.Id}' is available.")));
            }
        }

        if (!await testCases.AnyAsync(ruleSet.Id, ct).ConfigureAwait(false))
        {
            warnings.Add(Warning(ProblemCodes.NoTestCases, null, "The rule set has no test cases."));
        }

        return warnings;
    }

    private static Problem Warning(string code, string? nodeId, string message) =>
        new(code, ProblemSeverities.Warning, nodeId, message);
}
