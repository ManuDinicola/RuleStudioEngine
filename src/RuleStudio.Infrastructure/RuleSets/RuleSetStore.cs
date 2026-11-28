using Microsoft.EntityFrameworkCore;
using Npgsql;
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

    public async Task<bool> TrySaveAsync(CancellationToken ct)
    {
        try
        {
            await context.SaveChangesAsync(ct).ConfigureAwait(false);
            return true;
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
