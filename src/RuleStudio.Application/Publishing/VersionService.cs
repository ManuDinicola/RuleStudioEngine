using System.Text.Json;
using RuleStudio.Application.Audit;
using RuleStudio.Application.Ports;
using RuleStudio.Application.RuleSets;
using RuleStudio.Domain;

namespace RuleStudio.Application.Publishing;

/// <summary>
/// Reads, retires and restores versions, and archives rule sets (SPEC 2 section 8). Every change locks the rule set,
/// so changes to one rule set happen one after the other.
/// </summary>
public sealed class VersionService(IRuleSetStore store, IAuditWriter audit, ICurrentUser user, TimeProvider time)
{
    /// <summary>One version, published or retired.</summary>
    public async Task<RuleSetResult<RuleSetVersion>> GetAsync(string id, int version, CancellationToken ct)
    {
        if (RuleSetService.RefuseId<RuleSetVersion>(id) is { } refused)
        {
            return refused;
        }

        return await store.FindVersionAsync(id, version, ct).ConfigureAwait(false) is { } found
            ? Success(found)
            : NotFound<RuleSetVersion>();
    }

    /// <summary>
    /// Retires a published version. The highest version that is still published is active then. The request's text
    /// must have been checked.
    /// </summary>
    public async Task<RuleSetResult<Retirement>> RetireAsync(
        string id, int version, RetireRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (ChangeComment.Accept(request.Comment) is not { } comment)
        {
            return ChangeComment.Refusal<Retirement>();
        }

        if (RuleSetService.RefuseId<Retirement>(id) is { } refused)
        {
            return refused;
        }

        if (await store.LockAsync(id, ct).ConfigureAwait(false) is not { } ruleSet
            || await store.FindVersionForChangeAsync(id, version, ct).ConfigureAwait(false) is not { } found)
        {
            return NotFound<Retirement>();
        }

        if (ruleSet.ArchivedAt is not null)
        {
            return Archived<Retirement>();
        }

        if (found.Status != RuleSetVersionStatus.Published)
        {
            return Conflict<Retirement>("The version is already retired.");
        }

        // Read before the save, which is why the version being retired is left out here.
        var versions = await store.GetVersionsAsync(id, ct).ConfigureAwait(false);
        var active = versions
            .FirstOrDefault(other => other.Version != version && other.Status == RuleSetVersionStatus.Published)
            ?.Version;
        Retire(found, time.StoredNow());
        audit.Add(
            AuditAction.Retired,
            AuditEntityType.RuleSet,
            id,
            version,
            JsonSerializer.SerializeToElement(new { comment }));
        return await store.TrySaveAndNotifyAsync(id, ct).ConfigureAwait(false)
            ? Success(new Retirement(active))
            : Conflict<Retirement>("The rule set changed while the version was being retired.");
    }

    /// <summary>
    /// Copies a version's graph into the draft, replacing it. With <paramref name="ifMatch"/>, only when that is still
    /// the draft's entity tag.
    /// </summary>
    public async Task<RuleSetResult<DraftState>> RestoreAsync(
        string id, int version, string? ifMatch, CancellationToken ct)
    {
        if (RuleSetService.RefuseId<DraftState>(id) is { } refused)
        {
            return refused;
        }

        if (await store.LockAsync(id, ct).ConfigureAwait(false) is not { } ruleSet
            || await store.FindVersionAsync(id, version, ct).ConfigureAwait(false) is not { } found)
        {
            return NotFound<DraftState>();
        }

        if (ruleSet.ArchivedAt is not null)
        {
            return Archived<DraftState>();
        }

        var draft = await store.LockDraftAsync(id, ct).ConfigureAwait(false);
        if (ifMatch is not null
            && ifMatch != (draft is null
                ? RuleSetService.NewETag(await store.GetVersionsAsync(id, ct).ConfigureAwait(false))
                : RuleSetService.ETag(draft)))
        {
            return new RuleSetResult<DraftState>(null, RuleSetError.DraftConflict);
        }

        var now = time.StoredNow();
        if (draft is null)
        {
            draft = new RuleSetDraft
            {
                RuleSetId = id,
                Graph = found.Graph,
                BasedOnVersion = version,
                UpdatedAt = now,
                UpdatedBy = user.Name,
            };
            store.Add(draft);
        }
        else
        {
            draft.Graph = found.Graph;
            draft.BasedOnVersion = version;
            draft.UpdatedAt = now;
            draft.UpdatedBy = user.Name;
        }

        audit.Add(AuditAction.Restored, AuditEntityType.RuleSet, id, version);
        return await store.TrySaveAsync(ct).ConfigureAwait(false)
            ? Success(RuleSetService.Stored(draft))
            : new RuleSetResult<DraftState>(null, RuleSetError.DraftConflict);
    }

    /// <summary>Retires every version and archives the rule set. Its draft stays, and can only be read.</summary>
    public async Task<RuleSetResult<bool>> ArchiveAsync(string id, CancellationToken ct)
    {
        if (RuleSetService.RefuseId<bool>(id) is { } refused)
        {
            return refused;
        }

        if (await store.LockAsync(id, ct).ConfigureAwait(false) is not { } ruleSet)
        {
            return NotFound<bool>();
        }

        if (ruleSet.ArchivedAt is not null)
        {
            return Archived<bool>();
        }

        var now = time.StoredNow();
        var published = await store.FindPublishedForChangeAsync(id, ct).ConfigureAwait(false);
        foreach (var version in published)
        {
            Retire(version, now);
        }

        ruleSet.ArchivedAt = now;
        ruleSet.ArchivedBy = user.Name;
        audit.Add(
            AuditAction.Archived,
            AuditEntityType.RuleSet,
            id,
            details: JsonSerializer.SerializeToElement(
                new { retiredVersions = published.Select(version => version.Version).Order() }));
        return await store.TrySaveAndNotifyAsync(id, ct).ConfigureAwait(false)
            ? Success(true)
            : Conflict<bool>("The rule set changed while it was being archived.");
    }

    private void Retire(RuleSetVersion version, DateTimeOffset now)
    {
        version.Status = RuleSetVersionStatus.Retired;
        version.RetiredAt = now;
        version.RetiredBy = user.Name;
    }

    private static RuleSetResult<T> Success<T>(T value) => new(value, RuleSetError.None);

    private static RuleSetResult<T> NotFound<T>() => new(default, RuleSetError.NotFound);

    private static RuleSetResult<T> Conflict<T>(string detail) => new(default, RuleSetError.Conflict, detail);

    private static RuleSetResult<T> Archived<T>() => Conflict<T>("The rule set is archived.");
}
