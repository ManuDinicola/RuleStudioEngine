using RuleStudio.Application.RuleSets;
using RuleStudio.Domain;

namespace RuleStudio.Application.Ports;

/// <summary>
/// The stored rule sets and their drafts. It is one unit of work: what is added, changed or removed is written by
/// <see cref="TrySaveAsync"/>, together with the audit events of the same request. A lock starts a transaction, which
/// the save commits; without a save it is rolled back when the request ends.
/// </summary>
public interface IRuleSetStore
{
    /// <summary>The rule sets that match, ordered by name, then id. Takes one query.</summary>
    Task<IReadOnlyList<RuleSetListItem>> ListAsync(RuleSetFilter filter, CancellationToken ct);

    /// <summary>One rule set as the list shows it.</summary>
    Task<RuleSetListItem?> FindListItemAsync(string id, CancellationToken ct);

    /// <summary>The versions of a rule set, newest first.</summary>
    Task<IReadOnlyList<RuleSetVersionSummary>> GetVersionsAsync(string id, CancellationToken ct);

    /// <summary>The header of a rule set.</summary>
    Task<RuleSet?> FindAsync(string id, CancellationToken ct);

    /// <summary>
    /// The header of a rule set, locked until the unit of work ends: no one else can change, publish or archive it,
    /// or change its draft, meanwhile. Whatever was read before is forgotten. Changes to the header are saved.
    /// </summary>
    Task<RuleSet?> LockAsync(string id, CancellationToken ct);

    /// <summary>
    /// As <see cref="LockAsync"/>, but shared: others can take this lock too, and <see cref="LockAsync"/> waits for
    /// all of them. For changes to the draft, which its own row version keeps apart.
    /// </summary>
    Task<RuleSet?> LockSharedAsync(string id, CancellationToken ct);

    /// <summary>The stored draft as it is now, its row locked. Only after a lock. Changes to it are saved.</summary>
    Task<RuleSetDraft?> LockDraftAsync(string id, CancellationToken ct);

    /// <summary>One version, to change it.</summary>
    Task<RuleSetVersion?> FindVersionForChangeAsync(string id, int version, CancellationToken ct);

    /// <summary>The published versions, to change them.</summary>
    Task<IReadOnlyList<RuleSetVersion>> FindPublishedForChangeAsync(string id, CancellationToken ct);

    /// <summary>The stored draft. Changes to it are saved.</summary>
    Task<RuleSetDraft?> FindDraftAsync(string id, CancellationToken ct);

    /// <summary>One version, published or retired.</summary>
    Task<RuleSetVersion?> FindVersionAsync(string id, int version, CancellationToken ct);

    /// <summary>The highest published version.</summary>
    Task<RuleSetVersion?> FindActiveVersionAsync(string id, CancellationToken ct);

    /// <summary>Adds a rule set.</summary>
    void Add(RuleSet ruleSet);

    /// <summary>Adds a draft.</summary>
    void Add(RuleSetDraft draft);

    /// <summary>Adds a version.</summary>
    void Add(RuleSetVersion version);

    /// <summary>Removes a draft.</summary>
    void Remove(RuleSetDraft draft);

    /// <summary>Removes a rule set that has no versions, with its draft and its test cases.</summary>
    Task RemoveWithContentAsync(RuleSet ruleSet, CancellationToken ct);

    /// <summary>Writes the unit of work in one transaction, and releases its lock.</summary>
    /// <returns>
    /// <see langword="false"/>, with nothing written, when someone else got there first: a draft changed or went away
    /// since it was read, a key is already used, or a row that others now refer to cannot be removed.
    /// </returns>
    Task<bool> TrySaveAsync(CancellationToken ct);

    /// <summary>
    /// As <see cref="TrySaveAsync"/>, and tells the engines in the same transaction that the rule set changed: they
    /// hear of it when, and only when, it commits. Only after a lock.
    /// </summary>
    Task<bool> TrySaveAndNotifyAsync(string ruleSetId, CancellationToken ct);
}
