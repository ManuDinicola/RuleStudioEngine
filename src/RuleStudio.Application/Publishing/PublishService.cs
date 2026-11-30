using System.Text.Json;
using RuleStudio.Application.Audit;
using RuleStudio.Application.Conditions;
using RuleStudio.Application.Engine;
using RuleStudio.Application.Graphs;
using RuleStudio.Application.Ports;
using RuleStudio.Application.RuleSets;
using RuleStudio.Application.TestCases;
using RuleStudio.Application.Validation;
using RuleStudio.Domain;

namespace RuleStudio.Application.Publishing;

/// <summary>Publishes a draft as the next version of its rule set (SPEC 2 section 8).</summary>
public sealed class PublishService(
    IRuleSetStore ruleSets,
    IConditionStore conditions,
    ITestCaseStore testCases,
    GraphValidationService validation,
    TestCaseRunner runner,
    IAuditWriter audit,
    ICurrentUser user,
    TimeProvider time,
    PublishPolicy policy,
    PublishMetrics metrics)
{
    /// <summary>
    /// Publishes the draft the request names, in the order of the specification. The draft's entity tag, validation,
    /// the test cases and four eyes are checked first, with no transaction open; then one transaction writes. Gives
    /// the new version number. The request's text must have been checked.
    /// </summary>
    /// <exception cref="EngineUnavailableException">The engine cannot check the draft; nothing is written.</exception>
    /// <exception cref="EngineRequestTooLargeException">The expression is over the engine's size limit.</exception>
    public async Task<RuleSetResult<int>> PublishAsync(string id, PublishRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        RuleSetResult<int> result;
        try
        {
            result = await CheckAsync(id, request, ct).ConfigureAwait(false);
        }
        catch (EngineUnavailableException)
        {
            metrics.Rejected("engine-unavailable");
            throw;
        }
        catch (EngineRequestTooLargeException)
        {
            metrics.Rejected("payload-too-large");
            throw;
        }

        if (result.Error == RuleSetError.None)
        {
            metrics.Published();
        }
        else
        {
            metrics.Rejected(Reason(result.Error));
        }

        return result;
    }

    // Everything that needs the engine happens here.
    private async Task<RuleSetResult<int>> CheckAsync(string id, PublishRequest request, CancellationToken ct)
    {
        if (ChangeComment.Accept(request.Comment) is not { } comment)
        {
            return ChangeComment.Refusal<int>();
        }

        if (request.DraftEtag is not { } etag)
        {
            return Refused(RuleSetError.Invalid, "draftEtag: required.");
        }

        if (RuleSetService.RefuseId<int>(id) is { } refused)
        {
            return refused;
        }

        if (await ruleSets.FindAsync(id, ct).ConfigureAwait(false) is not { } ruleSet)
        {
            return Refused(RuleSetError.NotFound);
        }

        if (ruleSet.ArchivedAt is not null)
        {
            return Archived();
        }

        // 1. What is published is what the user saw.
        if (await ruleSets.FindDraftAsync(id, ct).ConfigureAwait(false) is not { } draft
            || RuleSetService.ETag(draft) != etag)
        {
            return Refused(RuleSetError.DraftConflict);
        }

        // 2. Full validation; warnings do not stop a publish.
        var problems = await validation.ValidateAsync(ruleSet, draft.Graph, ct).ConfigureAwait(false);
        if (problems.Any(problem => problem.Severity == ProblemSeverities.Error))
        {
            return GraphInvalid(problems);
        }

        var build = await BuildAsync(draft.Graph, ct).ConfigureAwait(false);
        if (build.Expression is not { } expression)
        {
            return GraphInvalid(build.Problems);
        }

        // 3. Every test case.
        var cases = await testCases.ListAsync(id, ct).ConfigureAwait(false);
        if (cases.Count == 0 && policy.RequireTestCases)
        {
            return Refused(RuleSetError.TestsRequired);
        }

        var run = await runner.RunAsync(ruleSet.ContextSchema, expression, cases, ct).ConfigureAwait(false);
        if (run.Value is not { } summary)
        {
            return new RuleSetResult<int>(0, run.Error, run.Detail, run.Problems);
        }

        if (summary.Failed > 0)
        {
            return new RuleSetResult<int>(0, RuleSetError.TestsFailed, TestRun: summary);
        }

        // 4. Four eyes. Names are compared without case: signing in with another spelling does not make another
        // person. The commit takes only this very draft, so its last editor is still this one then.
        if (policy.RequireFourEyes && string.Equals(draft.UpdatedBy, user.Name, StringComparison.OrdinalIgnoreCase))
        {
            return Refused(RuleSetError.FourEyesRequired);
        }

        return await CommitAsync(id, etag, comment, ct).ConfigureAwait(false);
    }

    // 5. The transaction. The rule set's lock holds back every other publish, retirement, archive and draft change of
    // it. What was read before the lock is read again. Nothing here calls the engine.
    private async Task<RuleSetResult<int>> CommitAsync(string id, string etag, string comment, CancellationToken ct)
    {
        if (await ruleSets.LockAsync(id, ct).ConfigureAwait(false) is not { } ruleSet)
        {
            return Refused(RuleSetError.NotFound);
        }

        if (ruleSet.ArchivedAt is not null)
        {
            return Archived();
        }

        if (await ruleSets.LockDraftAsync(id, ct).ConfigureAwait(false) is not { } draft
            || RuleSetService.ETag(draft) != etag)
        {
            return Refused(RuleSetError.DraftConflict);
        }

        // Locked until the commit, so that none is archived while this version comes to use it. An archive that came
        // first is seen here. A condition may only be archived while no published version uses it, and with this
        // check none comes to use it afterwards.
        var archived = await FindArchivedAsync(draft.Graph, ct).ConfigureAwait(false);
        if (archived.Count > 0)
        {
            return GraphInvalid(archived);
        }

        var build = await BuildAsync(draft.Graph, ct).ConfigureAwait(false);
        if (build.Expression is not { } expression)
        {
            return GraphInvalid(build.Problems);
        }

        // Retired versions count too: a number is never used again.
        var versions = await ruleSets.GetVersionsAsync(id, ct).ConfigureAwait(false);
        var next = versions.Count == 0 ? 1 : versions[0].Version + 1;
        ruleSets.Add(new RuleSetVersion
        {
            RuleSetId = id,
            Version = next,
            ContextSchema = ruleSet.ContextSchema,
            EvaluationMode = draft.Graph.EvaluationMode,
            Expression = JsonSerializer.SerializeToElement(expression, ExpressionBuilder.SerializerOptions),
            Graph = draft.Graph,
            Status = RuleSetVersionStatus.Published,
            Comment = comment,
            PublishedAt = time.StoredNow(),
            PublishedBy = user.Name,
        });
        ruleSets.Remove(draft);
        audit.Add(AuditAction.Published, AuditEntityType.RuleSet, id, next);
        return await ruleSets.TrySaveAndNotifyAsync(id, ct).ConfigureAwait(false)
            ? new RuleSetResult<int>(next, RuleSetError.None)
            : Refused(RuleSetError.Conflict, "The rule set changed while it was being published.");
    }

    private async Task<ExpressionBuildResult> BuildAsync(CanvasGraph graph, CancellationToken ct)
    {
        var pinned = await PinnedConditions.LoadAsync(conditions, graph, ct).ConfigureAwait(false);
        return ExpressionBuilder.Build(graph, pinned.Find);
    }

    private async Task<IReadOnlyList<Problem>> FindArchivedAsync(CanvasGraph graph, CancellationToken ct)
    {
        var pins = graph.Nodes.Where(node => node.Type == GraphNodeTypes.Condition).ToList();
        if (pins.Count == 0)
        {
            return [];
        }

        string[] ids = [.. pins.Select(node => node.Condition!.Id).Distinct(StringComparer.Ordinal)];
        var archived = (await conditions.LockSharedAsync(ids, ct).ConfigureAwait(false))
            .Where(condition => condition.ArchivedAt is not null)
            .Select(condition => condition.Id)
            .ToHashSet(StringComparer.Ordinal);
        return
        [
            .. pins.Where(node => archived.Contains(node.Condition!.Id)).Select(node => new Problem(
                ProblemCodes.ConditionUnknown,
                ProblemSeverities.Error,
                node.Id,
                $"Condition '{node.Condition!.Id}' is archived.")),
        ];
    }

    private static string Reason(RuleSetError error) => error switch
    {
        RuleSetError.Invalid => "request-invalid",
        RuleSetError.NotFound => "not-found",
        RuleSetError.Conflict => "conflict",
        RuleSetError.DraftConflict => "draft-conflict",
        RuleSetError.GraphInvalid => "graph-invalid",
        RuleSetError.TestsFailed => "tests-failed",
        RuleSetError.TestsRequired => "tests-required",
        RuleSetError.FourEyesRequired => "four-eyes-required",
        _ => throw new InvalidOperationException($"A publish cannot be refused with {error}."),
    };

    private static RuleSetResult<int> Refused(RuleSetError error, string? detail = null) => new(0, error, detail);

    private static RuleSetResult<int> Archived() => Refused(RuleSetError.Conflict, "The rule set is archived.");

    private static RuleSetResult<int> GraphInvalid(IReadOnlyList<Problem> problems) =>
        new(0, RuleSetError.GraphInvalid, Problems: problems);
}
