using RuleStudio.Domain;

namespace RuleStudio.Application.RuleSets;

/// <summary>
/// The stored rule sets and their drafts. It is one unit of work: what is added, changed or removed is written by
/// <see cref="TrySaveAsync"/>, together with the audit events of the same request.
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

    /// <summary>Removes a draft.</summary>
    void Remove(RuleSetDraft draft);

    /// <summary>Removes a rule set that has no versions, with its draft and its test cases.</summary>
    Task RemoveWithContentAsync(RuleSet ruleSet, CancellationToken ct);

    /// <summary>Writes the unit of work in one transaction.</summary>
    /// <returns>
    /// <see langword="false"/>, with nothing written, when someone else got there first: a draft changed or went away
    /// since it was read, a key is already used, or a row that others now refer to cannot be removed.
    /// </returns>
    Task<bool> TrySaveAsync(CancellationToken ct);
}
