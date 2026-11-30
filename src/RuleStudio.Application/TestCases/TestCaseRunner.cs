using System.Text.Json.Nodes;
using RuleStudio.Application.Engine;
using RuleStudio.Application.Ports;
using RuleStudio.Application.RuleSets;
using RuleStudio.Domain;

namespace RuleStudio.Application.TestCases;

/// <summary>Runs test cases through the engine, one after the other.</summary>
public sealed class TestCaseRunner(IEngineClient engine)
{
    /// <summary>
    /// Evaluates the expression on the context of each case. A case without a decision has failed, and its error says
    /// why. An expression the engine rejects gives <see cref="RuleSetError.GraphInvalid"/> with the problems.
    /// </summary>
    /// <exception cref="EngineUnavailableException">The engine cannot be reached; nothing is reported.</exception>
    public async Task<RuleSetResult<TestCaseRunSummary>> RunAsync(
        string contextSchema, JsonNode expression, IReadOnlyList<TestCase> cases, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(cases);
        var results = new List<TestCaseRunResult>(cases.Count);
        foreach (var testCase in cases)
        {
            EngineEvaluation evaluation;
            try
            {
                evaluation = await engine.EvaluateAsync(contextSchema, expression, testCase.Context, ct)
                    .ConfigureAwait(false);
            }
            catch (EngineRequestTooLargeException)
            {
                results.Add(NoDecision(testCase, "The context and the rules are too large for the engine."));
                continue;
            }

            if (evaluation is EngineExpressionInvalid invalid)
            {
                return new RuleSetResult<TestCaseRunSummary>(
                    null, RuleSetError.GraphInvalid, Problems: invalid.Problems);
            }

            results.Add(evaluation switch
            {
                EngineDecision decision => new TestCaseRunResult(
                    testCase.Id,
                    testCase.Name,
                    testCase.ExpectedDecision,
                    decision.Decision,
                    decision.Decision == testCase.ExpectedDecision,
                    null),
                EngineRuleFailure failure => NoDecision(testCase, $"The rule '{failure.RuleId}' failed."),
                EngineContextInvalid context => NoDecision(testCase, Describe(context)),
                _ => throw new InvalidOperationException($"Unknown evaluation {evaluation.GetType().Name}."),
            });
        }

        var passed = results.Count(result => result.Passed);
        return new RuleSetResult<TestCaseRunSummary>(
            new TestCaseRunSummary(passed, results.Count - passed, results), RuleSetError.None);
    }

    private static TestCaseRunResult NoDecision(TestCase testCase, string error) =>
        new(testCase.Id, testCase.Name, testCase.ExpectedDecision, null, false, error);

    private static string Describe(EngineContextInvalid context) =>
        "The context is invalid: " + string.Join(
            "; ",
            context.Errors.Select(error =>
                error.Field.Length == 0 ? error.Message : $"{error.Field}: {error.Message}"));
}
