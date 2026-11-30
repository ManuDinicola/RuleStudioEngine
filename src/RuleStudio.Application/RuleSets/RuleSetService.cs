using System.Globalization;
using System.Text.Json;
using RuleStudio.Application.Audit;
using RuleStudio.Application.Engine;
using RuleStudio.Application.Graphs;
using RuleStudio.Application.Ports;
using RuleStudio.Domain;

namespace RuleStudio.Application.RuleSets;

/// <summary>Rule sets and their drafts.</summary>
public sealed class RuleSetService(
    IRuleSetStore store, IAuditWriter audit, IEngineClient engine, ICurrentUser user, TimeProvider time)
{
    /// <summary>The longest rule set id. The database could not index a very long one.</summary>
    public const int MaxIdLength = 100;

    /// <summary>The longest name.</summary>
    public const int MaxNameLength = 200;

    /// <summary>The longest description.</summary>
    public const int MaxDescriptionLength = 2000;

    /// <summary>The longest search text.</summary>
    public const int MaxSearchLength = 200;

    private static readonly JsonElement Deleted = JsonElement.Parse("""{ "deleted": true }""");

    /// <summary>The rule sets that match the filter.</summary>
    public async Task<RuleSetResult<IReadOnlyList<RuleSetListItem>>> ListAsync(
        RuleSetFilter filter, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(filter);
        if (filter.Search is { } search && (search.Length > MaxSearchLength || !InputText.IsClean(search)))
        {
            return Invalid<IReadOnlyList<RuleSetListItem>>(
                $"search: at most {MaxSearchLength} characters, without U+0000.");
        }

        if (filter.ContextSchema is { } schema && !InputText.IsClean(schema))
        {
            return Invalid<IReadOnlyList<RuleSetListItem>>("contextSchema: must not contain U+0000.");
        }

        return Success(await store.ListAsync(filter, ct).ConfigureAwait(false));
    }

    /// <summary>One rule set with its versions.</summary>
    public async Task<RuleSetResult<RuleSetDetail>> GetAsync(string id, CancellationToken ct)
    {
        if (RefuseId<RuleSetDetail>(id) is { } refused)
        {
            return refused;
        }

        var item = await store.FindListItemAsync(id, ct).ConfigureAwait(false);
        return item is null
            ? NotFound<RuleSetDetail>()
            : Success(new RuleSetDetail(item, await store.GetVersionsAsync(id, ct).ConfigureAwait(false)));
    }

    /// <summary>Creates a rule set with an empty draft.</summary>
    public async Task<RuleSetResult<RuleSetDetail>> CreateAsync(NewRuleSet request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var name = request.Name?.Trim();
        var description = Description(request.Description);
        if (HeaderProblem(request.Id, name, description) is { } invalid)
        {
            return Invalid<RuleSetDetail>(invalid);
        }

        var id = request.Id!;
        var schemas = await engine.GetContextSchemasAsync(ct).ConfigureAwait(false);
        if (schemas.FirstOrDefault(schema => schema.Id == request.ContextSchema) is not { } contextSchema)
        {
            return Invalid<RuleSetDetail>("contextSchema: the engine has no such context schema.");
        }

        var now = Now();
        store.Add(new RuleSet
        {
            Id = id,
            Name = name!,
            Description = description,
            ContextSchema = contextSchema.Id,
            CreatedAt = now,
            CreatedBy = user.Name,
        });
        store.Add(new RuleSetDraft
        {
            RuleSetId = id,
            Graph = CanvasGraph.Empty(contextSchema.Id),
            UpdatedAt = now,
            UpdatedBy = user.Name,
        });
        audit.Add(AuditAction.RuleSetCreated, AuditEntityType.RuleSet, id);
        if (!await store.TrySaveAsync(ct).ConfigureAwait(false))
        {
            return Refused<RuleSetDetail>(RuleSetError.Conflict, "A rule set with this id already exists.");
        }

        return Success(new RuleSetDetail(
            new RuleSetListItem(
                id, name!, description, contextSchema.Id, null, true, user.Name, now, null, null, false),
            []));
    }

    /// <summary>Deletes a rule set that was never published, with its draft and test cases.</summary>
    public async Task<RuleSetResult<bool>> DeleteAsync(string id, CancellationToken ct)
    {
        if (RefuseId<bool>(id) is { } refused)
        {
            return refused;
        }

        // Locked, so that a first publish cannot come between the check and the removal.
        if (await store.LockAsync(id, ct).ConfigureAwait(false) is not { } ruleSet)
        {
            return NotFound<bool>();
        }

        if ((await store.GetVersionsAsync(id, ct).ConfigureAwait(false)).Count > 0)
        {
            return Refused<bool>(RuleSetError.Conflict, "Only a rule set that was never published can be deleted.");
        }

        await store.RemoveWithContentAsync(ruleSet, ct).ConfigureAwait(false);
        audit.Add(AuditAction.Archived, AuditEntityType.RuleSet, id, details: Deleted);
        return await store.TrySaveAsync(ct).ConfigureAwait(false)
            ? Success(true)
            : Refused<bool>(RuleSetError.Conflict, "The rule set changed while it was being deleted.");
    }

    /// <summary>
    /// The stored draft. Without one, what a new draft starts from: the graph of the active version, or only the
    /// decision.
    /// </summary>
    public async Task<RuleSetResult<DraftState>> GetDraftAsync(string id, CancellationToken ct)
    {
        if (RefuseId<DraftState>(id) is { } refused)
        {
            return refused;
        }

        if (await store.FindAsync(id, ct).ConfigureAwait(false) is not { } ruleSet)
        {
            return NotFound<DraftState>();
        }

        if (await store.FindDraftAsync(id, ct).ConfigureAwait(false) is { } draft)
        {
            return Success(Stored(draft));
        }

        // The tag and the graph come from this one read of the versions. A version's graph never changes.
        var versions = await store.GetVersionsAsync(id, ct).ConfigureAwait(false);
        var active = ActiveVersion(versions) is { } number
            ? await store.FindVersionAsync(id, number, ct).ConfigureAwait(false)
            : null;
        return Success(new DraftState(
            active?.Graph ?? CanvasGraph.Empty(ruleSet.ContextSchema),
            active?.Version,
            null,
            null,
            false,
            NewETag(versions)));
    }

    /// <summary>
    /// Saves the draft when <paramref name="ifMatch"/> is still its entity tag. The graph may have structural errors,
    /// but must be well formed (<see cref="GraphShapeCheck"/>). Its strings must have been checked for clean text.
    /// </summary>
    public async Task<RuleSetResult<DraftState>> SaveDraftAsync(
        string id, CanvasGraph graph, string ifMatch, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(graph);
        if (RefuseId<DraftState>(id) is { } refused)
        {
            return refused;
        }

        var problems = GraphShapeCheck.Check(graph);
        if (problems.Count > 0)
        {
            return new RuleSetResult<DraftState>(null, RuleSetError.Invalid, "The graph is malformed.", problems);
        }

        // Waits for a publish or an archive of the rule set, and sees what it did. Without the lock, a first draft
        // could be added to a rule set while it is being archived.
        if (await store.LockSharedAsync(id, ct).ConfigureAwait(false) is not { } ruleSet)
        {
            return NotFound<DraftState>();
        }

        if (ruleSet.ArchivedAt is not null)
        {
            return Archived<DraftState>();
        }

        if (graph.ContextSchema != ruleSet.ContextSchema)
        {
            return Invalid<DraftState>($"contextSchema: must be '{ruleSet.ContextSchema}', as for the rule set.");
        }

        var draft = await store.FindDraftAsync(id, ct).ConfigureAwait(false);

        // Without a draft, the versions say what the caller started from. They cannot change under the lock.
        var versions = draft is null ? await store.GetVersionsAsync(id, ct).ConfigureAwait(false) : [];
        if (ifMatch != (draft is null ? NewETag(versions) : ETag(draft)))
        {
            return Refused<DraftState>(RuleSetError.DraftConflict);
        }

        if (draft is null)
        {
            draft = new RuleSetDraft
            {
                RuleSetId = id,
                Graph = graph,
                BasedOnVersion = ActiveVersion(versions),
                UpdatedAt = Now(),
                UpdatedBy = user.Name,
            };
            store.Add(draft);
        }
        else
        {
            // The new time means the row is always written, so the database always checks the row version.
            draft.Graph = graph;
            draft.UpdatedAt = Now();
            draft.UpdatedBy = user.Name;
        }

        audit.Add(AuditAction.DraftSaved, AuditEntityType.RuleSet, id);
        return await store.TrySaveAsync(ct).ConfigureAwait(false)
            ? Success(Stored(draft))
            : Refused<DraftState>(RuleSetError.DraftConflict);
    }

    /// <summary>Discards the draft. With <paramref name="ifMatch"/>, only when that is still its entity tag.</summary>
    public async Task<RuleSetResult<bool>> DiscardDraftAsync(string id, string? ifMatch, CancellationToken ct)
    {
        if (RefuseId<bool>(id) is { } refused)
        {
            return refused;
        }

        if (await store.LockSharedAsync(id, ct).ConfigureAwait(false) is not { } ruleSet)
        {
            return NotFound<bool>();
        }

        if (ruleSet.ArchivedAt is not null)
        {
            return Archived<bool>();
        }

        if (await store.FindDraftAsync(id, ct).ConfigureAwait(false) is not { } draft)
        {
            return Refused<bool>(RuleSetError.NotFound, "The rule set has no draft.");
        }

        if (ifMatch is not null && ifMatch != ETag(draft))
        {
            return Refused<bool>(RuleSetError.DraftConflict);
        }

        store.Remove(draft);
        audit.Add(AuditAction.DraftDiscarded, AuditEntityType.RuleSet, id);
        return await store.TrySaveAsync(ct).ConfigureAwait(false)
            ? Success(true)
            : Refused<bool>(RuleSetError.DraftConflict);
    }

    internal static string? Description(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    // What is wrong with the header of a new rule set; the name and the description are already trimmed.
    internal static string? HeaderProblem(string? id, string? name, string? description)
    {
        if (id is not { Length: <= MaxIdLength } || !Slug.IsValid(id))
        {
            return $"id: required, at most {MaxIdLength} characters: lower-case letters and digits, in parts joined by "
                + "single dots or hyphens.";
        }

        if (string.IsNullOrEmpty(name) || name.Length > MaxNameLength || !InputText.IsClean(name))
        {
            return $"name: required, at most {MaxNameLength} characters, without U+0000.";
        }

        return description is not null
            && (description.Length > MaxDescriptionLength || !InputText.IsClean(description))
                ? $"description: at most {MaxDescriptionLength} characters, without U+0000."
                : null;
    }

    internal static string ETag(RuleSetDraft draft) =>
        string.Create(CultureInfo.InvariantCulture, $"\"{draft.Version}\"");

    // The entity tag of a draft that is not stored: the highest version, retired ones included, and the active one, or
    // 0 for none. A publish raises the first and a retirement of the active version changes the second, so a tag read
    // before either no longer matches. The versions come newest first.
    internal static string NewETag(IReadOnlyList<RuleSetVersionSummary> versions) => string.Create(
        CultureInfo.InvariantCulture,
        $"\"new-{(versions.Count == 0 ? 0 : versions[0].Version)}-{ActiveVersion(versions) ?? 0}\"");

    private static int? ActiveVersion(IReadOnlyList<RuleSetVersionSummary> versions) =>
        versions.FirstOrDefault(version => version.Status == RuleSetVersionStatus.Published)?.Version;

    internal static DraftState Stored(RuleSetDraft draft) =>
        new(draft.Graph, draft.BasedOnVersion, draft.UpdatedAt, draft.UpdatedBy, true, ETag(draft));

    // An id from a URL: one that cannot be stored is refused, one that no rule set can have is not looked up.
    internal static RuleSetResult<T>? RefuseId<T>(string id) =>
        !InputText.IsClean(id) ? Invalid<T>("id: must not contain U+0000.")
        : id.Length > MaxIdLength || !Slug.IsValid(id) ? NotFound<T>()
        : null;

    private static RuleSetResult<T> Success<T>(T value) => new(value, RuleSetError.None);

    private static RuleSetResult<T> Refused<T>(RuleSetError error, string? detail = null) =>
        new(default, error, detail);

    private static RuleSetResult<T> Invalid<T>(string detail) => Refused<T>(RuleSetError.Invalid, detail);

    private static RuleSetResult<T> NotFound<T>() => Refused<T>(RuleSetError.NotFound);

    private static RuleSetResult<T> Archived<T>() => Refused<T>(RuleSetError.Conflict, "The rule set is archived.");

    // PostgreSQL keeps microseconds: without the rest, a time reads back as it was answered.
    private DateTimeOffset Now()
    {
        var now = time.GetUtcNow();
        return now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMicrosecond));
    }
}
