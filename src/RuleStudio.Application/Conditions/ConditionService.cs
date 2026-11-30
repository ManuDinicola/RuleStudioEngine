using System.Text.Json;
using System.Text.Json.Nodes;
using RuleStudio.Application.Audit;
using RuleStudio.Application.Engine;
using RuleStudio.Application.Graphs;
using RuleStudio.Application.Ports;
using RuleStudio.Domain;

namespace RuleStudio.Application.Conditions;

/// <summary>The no-code conditions and their versions (SPEC 2 section 5).</summary>
public sealed class ConditionService(
    IConditionStore store, IAuditWriter audit, IEngineClient engine, ICurrentUser user, TimeProvider time)
{
    /// <summary>The longest condition id. The database could not index a very long one.</summary>
    public const int MaxIdLength = 100;

    /// <summary>The longest name.</summary>
    public const int MaxNameLength = 200;

    /// <summary>The longest description or version comment.</summary>
    public const int MaxTextLength = 2000;

    /// <summary>The conditions, with the content of their latest versions.</summary>
    public async Task<ConditionResult<IReadOnlyList<ConditionItem>>> ListAsync(
        string? contextSchema, bool includeArchived, CancellationToken ct)
    {
        if (contextSchema is not null && !InputText.IsClean(contextSchema))
        {
            return Invalid<IReadOnlyList<ConditionItem>>("contextSchema: must not contain U+0000.");
        }

        var stored = await store.ListAsync(contextSchema, includeArchived, ct).ConfigureAwait(false);
        var usage = await store.CountUsageAsync(ct).ConfigureAwait(false);
        return Success<IReadOnlyList<ConditionItem>>(
            [.. stored.Select(c => Item(c.Header, c.Latest, usage.GetValueOrDefault(c.Header.Id)))]);
    }

    /// <summary>One condition with all its versions.</summary>
    public async Task<ConditionResult<ConditionDetail>> GetAsync(string id, CancellationToken ct)
    {
        if (RefuseId<ConditionDetail>(id) is { } refused)
        {
            return refused;
        }

        return await store.FindAsync(id, ct).ConfigureAwait(false) is { } condition
            ? Success(await DetailAsync(condition, ct).ConfigureAwait(false))
            : NotFound<ConditionDetail>();
    }

    /// <summary>Creates a condition with version 1, when the engine accepts its definition.</summary>
    public async Task<ConditionResult<ConditionDetail>> CreateAsync(NewCondition request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Id is not { Length: <= MaxIdLength } id || !Slug.IsValid(id))
        {
            return Invalid<ConditionDetail>(
                $"id: required, at most {MaxIdLength} characters: lower-case letters and digits, in parts joined by "
                + "single dots or hyphens.");
        }

        var name = request.Name?.Trim();
        var description = Optional(request.Description);
        if ((HeaderProblem(name, description) ?? DefinitionProblem(request.Match, request.Clauses)) is { } invalid)
        {
            return Invalid<ConditionDetail>(invalid);
        }

        if (await FindSchemaAsync(request.ContextSchema, ct).ConfigureAwait(false) is not { } contextSchema)
        {
            return UnknownSchema<ConditionDetail>();
        }

        // Conditions and code rules share their ids. Between conditions, the primary key settles it on save.
        var rules = await engine.GetCodeRulesAsync(ct).ConfigureAwait(false);
        if (rules.Any(rule => string.Equals(rule.Id, id, StringComparison.OrdinalIgnoreCase)))
        {
            return Conflict<ConditionDetail>("A code rule has this id.");
        }

        var problems = await ValidateAsync(id, contextSchema, request.Match!, request.Clauses, ct)
            .ConfigureAwait(false);
        if (problems.Count > 0)
        {
            return Rejected<ConditionDetail>(problems);
        }

        var now = Now();
        var condition = new Condition
        {
            Id = id,
            Name = name!,
            Description = description,
            ContextSchema = contextSchema,
            CreatedAt = now,
            CreatedBy = user.Name,
        };
        store.Add(condition);
        store.Add(Version(id, 1, request.Match!, request.Clauses, null, now));
        audit.Add(AuditAction.ConditionCreated, AuditEntityType.Condition, id, 1);
        return await store.TrySaveAsync(ct).ConfigureAwait(false)
            ? Success(await DetailAsync(condition, ct).ConfigureAwait(false))
            : Conflict<ConditionDetail>("A condition with this id already exists.");
    }

    /// <summary>Saves the next version of a condition, when the engine accepts its definition.</summary>
    public async Task<ConditionResult<ConditionDetail>> AddVersionAsync(
        string id, NewConditionVersion request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (RefuseId<ConditionDetail>(id) is { } refused)
        {
            return refused;
        }

        var name = request.Name?.Trim();
        var description = Optional(request.Description);
        var comment = Optional(request.Comment);
        if ((HeaderProblem(name, description)
            ?? TextProblem("comment", comment)
            ?? DefinitionProblem(request.Match, request.Clauses)) is { } invalid)
        {
            return Invalid<ConditionDetail>(invalid);
        }

        if (await store.FindAsync(id, ct).ConfigureAwait(false) is not { } found)
        {
            return NotFound<ConditionDetail>();
        }

        if (found.ArchivedAt is not null)
        {
            return Archived<ConditionDetail>();
        }

        // Before the lock, so that a slow engine holds nothing up. The context schema cannot change meanwhile.
        var problems = await ValidateAsync(id, found.ContextSchema, request.Match!, request.Clauses, ct)
            .ConfigureAwait(false);
        if (problems.Count > 0)
        {
            return Rejected<ConditionDetail>(problems);
        }

        if (await store.LockAsync(id, ct).ConfigureAwait(false) is not { } condition)
        {
            return NotFound<ConditionDetail>();
        }

        if (condition.ArchivedAt is not null)
        {
            return Archived<ConditionDetail>();
        }

        var versions = await store.GetVersionsAsync(id, ct).ConfigureAwait(false);
        var next = versions[0].Version + 1;
        condition.Name = name!;
        condition.Description = description;
        store.Add(Version(id, next, request.Match!, request.Clauses, comment, Now()));
        audit.Add(AuditAction.ConditionVersionCreated, AuditEntityType.Condition, id, next);
        return await store.TrySaveAsync(ct).ConfigureAwait(false)
            ? Success(await DetailAsync(condition, ct).ConfigureAwait(false))
            : Conflict<ConditionDetail>("Another version was saved at the same time.");
    }

    /// <summary>Where the condition is used.</summary>
    public async Task<ConditionResult<IReadOnlyList<ConditionUsage>>> GetUsagesAsync(string id, CancellationToken ct)
    {
        if (RefuseId<IReadOnlyList<ConditionUsage>>(id) is { } refused)
        {
            return refused;
        }

        return await store.FindAsync(id, ct).ConfigureAwait(false) is null
            ? NotFound<IReadOnlyList<ConditionUsage>>()
            : Success(await store.GetUsagesAsync(id, ct).ConfigureAwait(false));
    }

    /// <summary>Archives a condition that no published rule set version uses.</summary>
    public async Task<ConditionResult<bool>> ArchiveAsync(string id, CancellationToken ct)
    {
        if (RefuseId<bool>(id) is { } refused)
        {
            return refused;
        }

        if (await store.LockAsync(id, ct).ConfigureAwait(false) is not { } condition)
        {
            return NotFound<bool>();
        }

        if (condition.ArchivedAt is not null)
        {
            return Archived<bool>();
        }

        var usages = await store.GetUsagesAsync(id, ct).ConfigureAwait(false);
        if (usages.Any(usage => usage.Status == nameof(RuleSetVersionStatus.Published)))
        {
            return Conflict<bool>("A published rule set version uses the condition.");
        }

        condition.ArchivedAt = Now();
        condition.ArchivedBy = user.Name;
        audit.Add(AuditAction.ConditionArchived, AuditEntityType.Condition, id);
        return await store.TrySaveAsync(ct).ConfigureAwait(false)
            ? Success(true)
            : Conflict<bool>("The condition changed while it was being archived.");
    }

    /// <summary>
    /// Tries a definition on a context, without saving anything. The condition need not exist: the editor tests it
    /// before the first save. The context and the reason are never logged.
    /// </summary>
    public async Task<ConditionResult<ConditionTestOutcome>> EvaluateAsync(
        string id, ConditionTest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (RefuseId<ConditionTestOutcome>(id) is { } refused)
        {
            return refused;
        }

        if (DefinitionProblem(request.Match, request.Clauses) is { } invalid)
        {
            return Invalid<ConditionTestOutcome>(invalid);
        }

        if (await FindSchemaAsync(request.ContextSchema, ct).ConfigureAwait(false) is not { } contextSchema)
        {
            return UnknownSchema<ConditionTestOutcome>();
        }

        var evaluation = await engine
            .EvaluateAsync(contextSchema, Expression(id, request.Match!, request.Clauses), request.Context, ct)
            .ConfigureAwait(false);
        return evaluation switch
        {
            EngineDecision decision => Success(new ConditionTestOutcome(
                decision.Decision, decision.Nodes.Count > 0 ? decision.Nodes[0].Reason : null)),
            EngineContextInvalid context => new ConditionResult<ConditionTestOutcome>(
                null, ConditionError.ContextInvalid, ContextErrors: context.Errors),
            EngineExpressionInvalid expression => Rejected<ConditionTestOutcome>(
                [.. expression.Problems.Select(WithoutNode)]),
            _ => throw new EngineUnavailableException("The engine reported a rule failure for a condition."),
        };
    }

    private static string? Optional(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    private static string? HeaderProblem(string? name, string? description) =>
        string.IsNullOrEmpty(name) || name.Length > MaxNameLength || !InputText.IsClean(name)
            ? $"name: required, at most {MaxNameLength} characters, without U+0000."
            : TextProblem("description", description);

    private static string? TextProblem(string member, string? text) =>
        text is not null && (text.Length > MaxTextLength || !InputText.IsClean(text))
            ? $"{member}: at most {MaxTextLength} characters, without U+0000."
            : null;

    // Only what is needed to send and store the definition. The engine judges what it says.
    private static string? DefinitionProblem(string? match, JsonElement clauses)
    {
        if (match is null || !InputText.IsClean(match))
        {
            return "match: required.";
        }

        if (clauses.ValueKind != JsonValueKind.Array)
        {
            return "clauses: required, a JSON array.";
        }

        return JsonInput.ContentProblem(clauses) is { } problem ? $"clauses: {problem}." : null;
    }

    // The expression of one condition node, as ExpressionBuilder writes it (SPEC 2 section 5.4).
    internal static JsonObject Expression(string id, string match, JsonElement clauses) => new()
    {
        ["id"] = "condition",
        ["kind"] = "condition",
        ["condition"] = new JsonObject
        {
            ["id"] = id,
            ["version"] = 1,
            ["match"] = match,
            ["clauses"] = JsonArray.Create(clauses),
        },
    };

    // The node id is one this class made up: there is no canvas node to point at.
    private static Problem WithoutNode(Problem problem) => problem with { NodeId = null };

    private async Task<string?> FindSchemaAsync(string? id, CancellationToken ct)
    {
        var schemas = await engine.GetContextSchemasAsync(ct).ConfigureAwait(false);
        return schemas.FirstOrDefault(schema => schema.Id == id)?.Id;
    }

    private async Task<IReadOnlyList<Problem>> ValidateAsync(
        string id, string contextSchema, string match, JsonElement clauses, CancellationToken ct)
    {
        var definition = new EngineRuleSetDefinition(
            id, 1, contextSchema, EvaluationModes.ShortCircuit, Expression(id, match, clauses));
        var problems = await engine.ValidateAsync(definition, ct).ConfigureAwait(false);
        return [.. problems.Select(WithoutNode)];
    }

    private ConditionVersion Version(
        string id, int version, string match, JsonElement clauses, string? comment, DateTimeOffset now) => new()
        {
            ConditionId = id,
            Version = version,
            Definition = JsonSerializer.SerializeToElement(new { match, clauses }),
            Comment = comment,
            CreatedAt = now,
            CreatedBy = user.Name,
        };

    private async Task<ConditionDetail> DetailAsync(Condition condition, CancellationToken ct)
    {
        var versions = await store.GetVersionsAsync(condition.Id, ct).ConfigureAwait(false);
        var usage = await store.CountUsageAsync(ct).ConfigureAwait(false);
        return new ConditionDetail(
            Item(condition, versions[0], usage.GetValueOrDefault(condition.Id)),
            [.. versions.Select(version => new ConditionVersionItem(
                version.Version,
                Match(version),
                Clauses(version),
                version.Comment,
                version.CreatedBy,
                version.CreatedAt))]);
    }

    private static ConditionItem Item(Condition condition, ConditionVersion latest, int usedBy) => new(
        condition.Id,
        condition.Name,
        condition.Description,
        condition.ContextSchema,
        latest.Version,
        Match(latest),
        Clauses(latest),
        usedBy,
        condition.ArchivedAt is not null);

    private static string Match(ConditionVersion version) => version.Definition.GetProperty("match").GetString()!;

    private static JsonElement Clauses(ConditionVersion version) => version.Definition.GetProperty("clauses");

    // An id from a URL: one that cannot be stored is refused, one that no condition can have is not looked up.
    private static ConditionResult<T>? RefuseId<T>(string id) =>
        !InputText.IsClean(id) ? Invalid<T>("id: must not contain U+0000.")
        : id.Length > MaxIdLength || !Slug.IsValid(id) ? NotFound<T>()
        : null;

    private static ConditionResult<T> Success<T>(T value) => new(value, ConditionError.None);

    private static ConditionResult<T> Invalid<T>(string detail) => new(default, ConditionError.Invalid, detail);

    private static ConditionResult<T> UnknownSchema<T>() =>
        Invalid<T>("contextSchema: the engine has no such context schema.");

    private static ConditionResult<T> NotFound<T>() => new(default, ConditionError.NotFound);

    private static ConditionResult<T> Conflict<T>(string detail) => new(default, ConditionError.Conflict, detail);

    private static ConditionResult<T> Archived<T>() => Conflict<T>("The condition is archived.");

    private static ConditionResult<T> Rejected<T>(IReadOnlyList<Problem> problems) =>
        new(default, ConditionError.DefinitionInvalid, Problems: problems);

    // PostgreSQL keeps microseconds: without the rest, a time reads back as it was answered.
    private DateTimeOffset Now()
    {
        var now = time.GetUtcNow();
        return now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMicrosecond));
    }
}
