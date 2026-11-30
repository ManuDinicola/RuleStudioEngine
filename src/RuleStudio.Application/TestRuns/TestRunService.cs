using RuleStudio.Application.Conditions;
using RuleStudio.Application.Engine;
using RuleStudio.Application.Graphs;
using RuleStudio.Application.Ports;
using RuleStudio.Application.RuleSets;
using RuleStudio.Application.Validation;
using RuleStudio.Domain;

namespace RuleStudio.Application.TestRuns;

/// <summary>Test runs (SPEC 2 section 6.6). Nothing is stored, logged or audited.</summary>
public sealed class TestRunService(IRuleSetStore ruleSets, IConditionStore conditions, IEngineClient engine)
{
    private const string Satisfied = "Satisfied";
    private const string NotSatisfied = "NotSatisfied";
    private const string Error = "Error";

    /// <summary>
    /// Evaluates a graph on a context. Errors of the nodes connected to the decision refuse the run; nodes that are
    /// not connected are left out. The request's strings must have been checked for clean text.
    /// </summary>
    public async Task<RuleSetResult<TestRunOutcome>> RunAsync(
        string id, TestRunRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var (ruleSet, refusal) = await GraphRequest
            .CheckAsync<TestRunOutcome>(ruleSets, id, request.Graph, ct)
            .ConfigureAwait(false);
        if (refusal is not null)
        {
            return refusal;
        }

        var graph = request.Graph!;
        var pinned = await PinnedConditions.LoadAsync(conditions, graph, ct).ConfigureAwait(false);
        var build = ExpressionBuilder.Build(graph, pinned.Find);
        if (build.Expression is not { } expression)
        {
            return GraphInvalid(build.Problems);
        }

        var evaluation = await engine.EvaluateAsync(ruleSet!.ContextSchema, expression, request.Context, ct)
            .ConfigureAwait(false);
        return evaluation switch
        {
            EngineDecision decision => Success(new TestRunOutcome(
                decision.Decision,
                decision.DurationMs,
                [
                    new TestRunNode(CanvasGraph.DecisionNodeId, decision.Decision ? Satisfied : NotSatisfied),
                    .. decision.Nodes.Select(node => new TestRunNode(node.NodeId, node.Result, node.Reason)),
                ])),
            EngineRuleFailure failure => Success(
                new TestRunOutcome(null, null, [new TestRunNode(failure.NodeId, Error)])),
            EngineContextInvalid context => new RuleSetResult<TestRunOutcome>(
                null, RuleSetError.ContextInvalid, ContextErrors: context.Errors),
            EngineExpressionInvalid invalid => GraphInvalid(invalid.Problems),
            _ => throw new InvalidOperationException($"Unknown evaluation {evaluation.GetType().Name}."),
        };
    }

    private static RuleSetResult<TestRunOutcome> Success(TestRunOutcome outcome) => new(outcome, RuleSetError.None);

    private static RuleSetResult<TestRunOutcome> GraphInvalid(IReadOnlyList<Problem> problems) =>
        new(null, RuleSetError.GraphInvalid, Problems: problems);
}
