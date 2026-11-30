using RuleStudio.Application.Conditions;
using RuleStudio.Domain;

namespace RuleStudio.Application.Ports;

/// <summary>
/// The stored conditions. It is one unit of work: what is added or changed is written by <see cref="TrySaveAsync"/>,
/// together with the audit events of the same request.
/// </summary>
public interface IConditionStore
{
    /// <summary>The conditions that match, with their latest versions, ordered by name, then id.</summary>
    Task<IReadOnlyList<StoredCondition>> ListAsync(string? contextSchema, bool includeArchived, CancellationToken ct);

    /// <summary>The header of a condition. Changes to it are not saved.</summary>
    Task<Condition?> FindAsync(string id, CancellationToken ct);

    /// <summary>
    /// The header of a condition, locked until the unit of work ends, so that changes to one condition happen one
    /// after the other. Changes to it are saved.
    /// </summary>
    Task<Condition?> LockAsync(string id, CancellationToken ct);

    /// <summary>
    /// The headers of these conditions, locked in id order until the transaction that is already open ends: none of
    /// them can be archived or get a new version meanwhile. Others can take the same lock.
    /// </summary>
    Task<IReadOnlyList<Condition>> LockSharedAsync(IReadOnlyCollection<string> ids, CancellationToken ct);

    /// <summary>
    /// Starts a transaction and locks the conditions with these ids that exist, in id order, so that no one can add a
    /// version to them or archive them until the unit of work ends. Saving the unit of work commits it.
    /// </summary>
    Task LockAsync(IReadOnlyCollection<string> ids, CancellationToken ct);

    /// <summary>The versions of a condition, newest first.</summary>
    Task<IReadOnlyList<ConditionVersion>> GetVersionsAsync(string id, CancellationToken ct);

    /// <summary>Every version of the conditions with these ids, in no particular order.</summary>
    Task<IReadOnlyList<ConditionVersion>> FindVersionsAsync(
        IReadOnlyCollection<string> conditionIds, CancellationToken ct);

    /// <summary>
    /// Every draft and rule set version that pins the condition, those of archived rule sets too: ordered by rule set
    /// name, then id, the draft before the versions, newest first, then by condition version.
    /// </summary>
    Task<IReadOnlyList<ConditionUsage>> GetUsagesAsync(string id, CancellationToken ct);

    /// <summary>
    /// By condition id, how many rule sets that are not archived use it in their draft or a published version.
    /// </summary>
    Task<IReadOnlyDictionary<string, int>> CountUsageAsync(CancellationToken ct);

    /// <summary>Adds a condition.</summary>
    void Add(Condition condition);

    /// <summary>Adds a version.</summary>
    void Add(ConditionVersion version);

    /// <summary>Writes the unit of work in one transaction, and releases its lock.</summary>
    /// <returns><see langword="false"/>, with nothing written, when a key is already used.</returns>
    Task<bool> TrySaveAsync(CancellationToken ct);
}
