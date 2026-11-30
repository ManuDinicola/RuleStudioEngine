using Microsoft.EntityFrameworkCore;
using Npgsql;
using RuleStudio.Application.Ports;
using RuleStudio.Application.RuleSets;
using RuleStudio.Domain;
using RuleStudio.Infrastructure.Persistence;

namespace RuleStudio.Infrastructure.RuleSets;

internal sealed class RuleSetStore(RuleStudioDbContext context) : IRuleSetStore
{
    private const string Escape = "\\";

    public async Task<IReadOnlyList<RuleSetListItem>> ListAsync(RuleSetFilter filter, CancellationToken ct)
    {
        var sets = context.RuleSets.AsNoTracking();
        if (!filter.IncludeArchived)
        {
            sets = sets.Where(ruleSet => ruleSet.ArchivedAt == null);
        }

        if (!string.IsNullOrWhiteSpace(filter.ContextSchema))
        {
            sets = sets.Where(ruleSet => ruleSet.ContextSchema == filter.ContextSchema);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            // The search text is matched as it is: its wildcards are escaped.
            var pattern = "%" + filter.Search
                .Replace(Escape, Escape + Escape, StringComparison.Ordinal)
                .Replace("%", Escape + "%", StringComparison.Ordinal)
                .Replace("_", Escape + "_", StringComparison.Ordinal) + "%";
            sets = sets.Where(ruleSet => EF.Functions.ILike(ruleSet.Name, pattern, Escape)
                || EF.Functions.ILike(ruleSet.Id, pattern, Escape));
        }

        return await Items(sets.OrderBy(ruleSet => ruleSet.Name).ThenBy(ruleSet => ruleSet.Id))
            .ToListAsync(ct)
            .ConfigureAwait(false);
    }

    public Task<RuleSetListItem?> FindListItemAsync(string id, CancellationToken ct) =>
        Items(context.RuleSets.AsNoTracking().Where(ruleSet => ruleSet.Id == id)).SingleOrDefaultAsync(ct);

    public async Task<IReadOnlyList<RuleSetVersionSummary>> GetVersionsAsync(string id, CancellationToken ct) =>
        await context.Versions
            .Where(version => version.RuleSetId == id)
            .OrderByDescending(version => version.Version)
            .Select(version => new RuleSetVersionSummary(
                version.Version, version.Status, version.PublishedBy, version.PublishedAt, version.Comment))
            .ToListAsync(ct)
            .ConfigureAwait(false);

    public Task<RuleSet?> FindAsync(string id, CancellationToken ct) =>
        context.RuleSets.SingleOrDefaultAsync(ruleSet => ruleSet.Id == id, ct);

    // The queries with a lock are not composed over, so that the lock stays on the statement itself. In the read
    // committed isolation level, a lock that had to wait gives the row as it was committed meanwhile.
    public Task<RuleSet?> LockAsync(string id, CancellationToken ct) =>
        LockSetAsync($"select * from rules.rule_set where id = {id} for update", ct);

    public Task<RuleSet?> LockSharedAsync(string id, CancellationToken ct) =>
        LockSetAsync($"select * from rules.rule_set where id = {id} for share", ct);

    public async Task<RuleSetDraft?> LockDraftAsync(string id, CancellationToken ct)
    {
        RequireTransaction();

        // The row version is a system column, which "*" leaves out.
        var rows = await context.Drafts
            .FromSql($"select *, xmin from rules.rule_set_draft where rule_set_id = {id} for update")
            .ToListAsync(ct)
            .ConfigureAwait(false);
        return rows.SingleOrDefault();
    }

    public Task<RuleSetVersion?> FindVersionForChangeAsync(string id, int version, CancellationToken ct) =>
        context.Versions.SingleOrDefaultAsync(item => item.RuleSetId == id && item.Version == version, ct);

    public async Task<IReadOnlyList<RuleSetVersion>> FindPublishedForChangeAsync(string id, CancellationToken ct) =>
        await context.Versions
            .Where(version => version.RuleSetId == id && version.Status == RuleSetVersionStatus.Published)
            .ToListAsync(ct)
            .ConfigureAwait(false);

    public Task<RuleSetDraft?> FindDraftAsync(string id, CancellationToken ct) =>
        context.Drafts.SingleOrDefaultAsync(draft => draft.RuleSetId == id, ct);

    public Task<RuleSetVersion?> FindVersionAsync(string id, int version, CancellationToken ct) =>
        context.Versions.AsNoTracking()
            .SingleOrDefaultAsync(item => item.RuleSetId == id && item.Version == version, ct);

    public Task<RuleSetVersion?> FindActiveVersionAsync(string id, CancellationToken ct) =>
        context.Versions.AsNoTracking()
            .Where(version => version.RuleSetId == id && version.Status == RuleSetVersionStatus.Published)
            .OrderByDescending(version => version.Version)
            .FirstOrDefaultAsync(ct);

    public void Add(RuleSet ruleSet) => context.RuleSets.Add(ruleSet);

    public void Add(RuleSetDraft draft) => context.Drafts.Add(draft);

    public void Add(RuleSetVersion version) => context.Versions.Add(version);

    public void Remove(RuleSetDraft draft) => context.Drafts.Remove(draft);

    public async Task RemoveWithContentAsync(RuleSet ruleSet, CancellationToken ct)
    {
        if (await FindDraftAsync(ruleSet.Id, ct).ConfigureAwait(false) is { } draft)
        {
            context.Drafts.Remove(draft);
        }

        context.TestCases.RemoveRange(await context.TestCases
            .Where(testCase => testCase.RuleSetId == ruleSet.Id)
            .ToListAsync(ct)
            .ConfigureAwait(false));
        context.RuleSets.Remove(ruleSet);
    }

    public Task<bool> TrySaveAsync(CancellationToken ct) => SaveAsync(null, ct);

    public Task<bool> TrySaveAndNotifyAsync(string ruleSetId, CancellationToken ct)
    {
        RequireTransaction();
        return SaveAsync(ruleSetId, ct);
    }

    private async Task<bool> SaveAsync(string? changedRuleSet, CancellationToken ct)
    {
        try
        {
            await context.SaveChangesAsync(ct).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation or PostgresErrorCodes.ForeignKeyViolation,
        })
        {
            return false;
        }

        if (changedRuleSet is not null)
        {
            // The channel the engine listens on. PostgreSQL delivers it at the commit.
            await context.Database
                .ExecuteSqlAsync($"select pg_notify('rules_changed', {changedRuleSet})", ct)
                .ConfigureAwait(false);
        }

        if (context.Database.CurrentTransaction is { } transaction)
        {
            // Not cancelled: a caller who gave up must not be left guessing whether it was written.
            await transaction.CommitAsync(CancellationToken.None).ConfigureAwait(false);
            await transaction.DisposeAsync().ConfigureAwait(false);
        }

        return true;
    }

    private async Task<RuleSet?> LockSetAsync(FormattableString query, CancellationToken ct)
    {
        // Read again under the lock: EF would otherwise give back what it already holds, however old.
        context.ChangeTracker.Clear();
        await context.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
        var rows = await context.RuleSets.FromSql(query).ToListAsync(ct).ConfigureAwait(false);
        return rows.SingleOrDefault();
    }

    private void RequireTransaction()
    {
        if (context.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("The rule set must be locked first.");
        }
    }

    // One query: the draft's graph and the versions' content are not read.
    private IQueryable<RuleSetListItem> Items(IQueryable<RuleSet> sets) => sets
        .Select(ruleSet => new
        {
            RuleSet = ruleSet,
            Draft = context.Drafts
                .Where(draft => draft.RuleSetId == ruleSet.Id)
                .Select(draft => new { draft.UpdatedBy, draft.UpdatedAt })
                .FirstOrDefault(),
            Active = context.Versions
                .Where(version => version.RuleSetId == ruleSet.Id && version.Status == RuleSetVersionStatus.Published)
                .Max(version => (int?)version.Version),
            Last = context.Versions
                .Where(version => version.RuleSetId == ruleSet.Id)
                .OrderByDescending(version => version.PublishedAt)
                .ThenByDescending(version => version.Version)
                .Select(version => new { version.PublishedBy, version.PublishedAt })
                .FirstOrDefault(),
        })
        .Select(row => new RuleSetListItem(
            row.RuleSet.Id,
            row.RuleSet.Name,
            row.RuleSet.Description,
            row.RuleSet.ContextSchema,
            row.Active,
            row.Draft != null,
            row.Draft == null ? null : row.Draft.UpdatedBy,
            row.Draft == null ? null : (DateTimeOffset?)row.Draft.UpdatedAt,
            row.Last == null ? null : row.Last.PublishedBy,
            row.Last == null ? null : (DateTimeOffset?)row.Last.PublishedAt,
            row.RuleSet.ArchivedAt != null));
}
