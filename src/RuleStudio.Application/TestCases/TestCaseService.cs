using System.Text.Json;
using System.Text.Json.Nodes;
using RuleStudio.Application.Audit;
using RuleStudio.Application.Conditions;
using RuleStudio.Application.Graphs;
using RuleStudio.Application.Ports;
using RuleStudio.Application.RuleSets;
using RuleStudio.Application.Validation;
using RuleStudio.Domain;

namespace RuleStudio.Application.TestCases;

/// <summary>
/// The test cases of a rule set (SPEC 2 section 7). Their contexts may hold personal data: they are never logged or
/// audited.
/// </summary>
public sealed class TestCaseService(
    IRuleSetStore ruleSets,
    ITestCaseStore store,
    IConditionStore conditions,
    TestCaseRunner runner,
    IAuditWriter audit,
    ICurrentUser user,
    TimeProvider time)
{
    /// <summary>The longest name.</summary>
    public const int MaxNameLength = 200;

    private const string NotSaved =
        "A test case with this name already exists, or what is being saved changed meanwhile.";

    /// <summary>The test cases of a rule set, by name.</summary>
    public async Task<RuleSetResult<IReadOnlyList<TestCaseItem>>> ListAsync(string id, CancellationToken ct)
    {
        var (_, refusal) = await FindRuleSetAsync<IReadOnlyList<TestCaseItem>>(id, ct).ConfigureAwait(false);
        if (refusal is not null)
        {
            return refusal;
        }

        var cases = await store.ListAsync(id, ct).ConfigureAwait(false);
        return Success<IReadOnlyList<TestCaseItem>>([.. cases.Select(Item)]);
    }

    /// <summary>Creates a test case. The context's text must have been checked.</summary>
    public async Task<RuleSetResult<TestCaseItem>> CreateAsync(string id, TestCaseInput input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (InputProblem(input) is { } invalid)
        {
            return Invalid<TestCaseItem>(invalid);
        }

        var (_, refusal) = await FindForChangeAsync<TestCaseItem>(id, ct).ConfigureAwait(false);
        if (refusal is not null)
        {
            return refusal;
        }

        var testCase = new TestCase
        {
            Id = Guid.CreateVersion7(),
            RuleSetId = id,
            Name = input.Name!.Trim(),
            Context = input.Context,
            ExpectedDecision = input.ExpectedDecision!.Value,
            UpdatedAt = Now(),
            UpdatedBy = user.Name,
        };
        store.Add(testCase);
        return await SaveAsync(AuditAction.TestCaseCreated, testCase, Item(testCase), ct).ConfigureAwait(false);
    }

    /// <summary>Replaces the content of a test case. The context's text must have been checked.</summary>
    public async Task<RuleSetResult<TestCaseItem>> UpdateAsync(
        string id, string caseId, TestCaseInput input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (InputProblem(input) is { } invalid)
        {
            return Invalid<TestCaseItem>(invalid);
        }

        var (_, refusal) = await FindForChangeAsync<TestCaseItem>(id, ct).ConfigureAwait(false);
        if (refusal is not null)
        {
            return refusal;
        }

        if (await FindCaseAsync(id, caseId, ct).ConfigureAwait(false) is not { } testCase)
        {
            return NotFound<TestCaseItem>();
        }

        testCase.Name = input.Name!.Trim();
        testCase.Context = input.Context;
        testCase.ExpectedDecision = input.ExpectedDecision!.Value;
        testCase.UpdatedAt = Now();
        testCase.UpdatedBy = user.Name;
        return await SaveAsync(AuditAction.TestCaseUpdated, testCase, Item(testCase), ct).ConfigureAwait(false);
    }

    /// <summary>Deletes a test case.</summary>
    public async Task<RuleSetResult<bool>> DeleteAsync(string id, string caseId, CancellationToken ct)
    {
        var (_, refusal) = await FindForChangeAsync<bool>(id, ct).ConfigureAwait(false);
        if (refusal is not null)
        {
            return refusal;
        }

        if (await FindCaseAsync(id, caseId, ct).ConfigureAwait(false) is not { } testCase)
        {
            return NotFound<bool>();
        }

        store.Remove(testCase);
        return await SaveAsync(AuditAction.TestCaseDeleted, testCase, true, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Runs every test case against a version, retired ones too. Without a version, against the draft; without a
    /// stored draft, against what a new one starts from.
    /// </summary>
    public async Task<RuleSetResult<TestCaseRunSummary>> RunAsync(string id, int? version, CancellationToken ct)
    {
        var (ruleSet, refusal) = await FindRuleSetAsync<TestCaseRunSummary>(id, ct).ConfigureAwait(false);
        if (refusal is not null)
        {
            return refusal;
        }

        JsonNode expression;
        var contextSchema = ruleSet!.ContextSchema;
        if (version is { } number)
        {
            if (await ruleSets.FindVersionAsync(id, number, ct).ConfigureAwait(false) is not { } published)
            {
                return NotFound<TestCaseRunSummary>();
            }

            contextSchema = published.ContextSchema;
            expression = JsonObject.Create(published.Expression)!;
        }
        else
        {
            var graph = (await ruleSets.FindDraftAsync(id, ct).ConfigureAwait(false))?.Graph
                ?? (await ruleSets.FindActiveVersionAsync(id, ct).ConfigureAwait(false))?.Graph
                ?? CanvasGraph.Empty(contextSchema);
            var pinned = await PinnedConditions.LoadAsync(conditions, graph, ct).ConfigureAwait(false);
            var build = ExpressionBuilder.Build(graph, pinned.Find);
            if (build.Expression is null)
            {
                return new RuleSetResult<TestCaseRunSummary>(
                    null, RuleSetError.GraphInvalid, Problems: build.Problems);
            }

            expression = build.Expression;
        }

        var cases = await store.ListAsync(id, ct).ConfigureAwait(false);
        return await runner.RunAsync(contextSchema, expression, cases, ct).ConfigureAwait(false);
    }

    // The event says which rule set the case belongs to, and nothing of its content.
    private async Task<RuleSetResult<T>> SaveAsync<T>(
        AuditAction action, TestCase testCase, T value, CancellationToken ct)
    {
        audit.Add(
            action,
            AuditEntityType.TestCase,
            testCase.Id.ToString(),
            details: JsonSerializer.SerializeToElement(new { ruleSetId = testCase.RuleSetId }));
        return await store.TrySaveAsync(ct).ConfigureAwait(false)
            ? Success(value)
            : Conflict<T>(NotSaved);
    }

    private async Task<(RuleSet? RuleSet, RuleSetResult<T>? Refusal)> FindRuleSetAsync<T>(
        string id, CancellationToken ct)
    {
        if (RuleSetService.RefuseId<T>(id) is { } refused)
        {
            return (null, refused);
        }

        return await ruleSets.FindAsync(id, ct).ConfigureAwait(false) is { } ruleSet
            ? (ruleSet, null)
            : (null, NotFound<T>());
    }

    // The test cases of an archived rule set can be read and run, not changed.
    private async Task<(RuleSet? RuleSet, RuleSetResult<T>? Refusal)> FindForChangeAsync<T>(
        string id, CancellationToken ct)
    {
        var found = await FindRuleSetAsync<T>(id, ct).ConfigureAwait(false);
        return found.RuleSet?.ArchivedAt is null ? found : (null, Conflict<T>("The rule set is archived."));
    }

    private async Task<TestCase?> FindCaseAsync(string id, string caseId, CancellationToken ct) =>
        Guid.TryParse(caseId, out var parsed)
            ? await store.FindAsync(id, parsed, ct).ConfigureAwait(false)
            : null;

    // The context must be storable as jsonb. Whether it fits the context schema, a run says.
    private static string? InputProblem(TestCaseInput input)
    {
        var name = input.Name?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > MaxNameLength || !InputText.IsClean(name))
        {
            return $"name: required, at most {MaxNameLength} characters, without U+0000.";
        }

        if (input.Context.ValueKind != JsonValueKind.Object)
        {
            return "context: required, a JSON object.";
        }

        if (JsonInput.ContentProblem(input.Context) is { } problem)
        {
            return $"context: {problem}.";
        }

        return input.ExpectedDecision is null ? "expectedDecision: required, true or false." : null;
    }

    private static TestCaseItem Item(TestCase testCase) => new(
        testCase.Id,
        testCase.Name,
        testCase.Context,
        testCase.ExpectedDecision,
        testCase.UpdatedAt,
        testCase.UpdatedBy);

    private static RuleSetResult<T> Success<T>(T value) => new(value, RuleSetError.None);

    private static RuleSetResult<T> Invalid<T>(string detail) => new(default, RuleSetError.Invalid, detail);

    private static RuleSetResult<T> NotFound<T>() => new(default, RuleSetError.NotFound);

    private static RuleSetResult<T> Conflict<T>(string detail) => new(default, RuleSetError.Conflict, detail);

    // PostgreSQL keeps microseconds: without the rest, a time reads back as it was answered.
    private DateTimeOffset Now()
    {
        var now = time.GetUtcNow();
        return now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMicrosecond));
    }
}
