using Microsoft.EntityFrameworkCore;
using Npgsql;
using RuleStudio.Application.Conditions;
using RuleStudio.Application.Ports;
using RuleStudio.Domain;
using RuleStudio.Infrastructure.Persistence;

namespace RuleStudio.Infrastructure.Conditions;

// The lock is a row lock in a transaction that TrySaveAsync commits. Without a save, disposing the request's context
// rolls it back.
internal sealed class ConditionStore(RuleStudioDbContext context) : IConditionStore
{
    public async Task<IReadOnlyList<StoredCondition>> ListAsync(
        string? contextSchema, bool includeArchived, CancellationToken ct)
    {
        var conditions = context.Conditions.AsNoTracking();
        if (!includeArchived)
        {
            conditions = conditions.Where(condition => condition.ArchivedAt == null);
        }

        if (!string.IsNullOrWhiteSpace(contextSchema))
        {
            conditions = conditions.Where(condition => condition.ContextSchema == contextSchema);
        }

        var headers = await conditions
            .OrderBy(condition => condition.Name)
            .ThenBy(condition => condition.Id)
            .ToListAsync(ct)
            .ConfigureAwait(false);
        var latest = await context.ConditionVersions.AsNoTracking()
            .Where(version => version.Version == context.ConditionVersions
                .Where(other => other.ConditionId == version.ConditionId)
                .Max(other => other.Version))
            .ToDictionaryAsync(version => version.ConditionId, StringComparer.Ordinal, ct)
            .ConfigureAwait(false);
        return [.. headers.Select(header => new StoredCondition(header, latest[header.Id]))];
    }

    public Task<Condition?> FindAsync(string id, CancellationToken ct) =>
        context.Conditions.AsNoTracking().SingleOrDefaultAsync(condition => condition.Id == id, ct);

    public async Task<Condition?> LockAsync(string id, CancellationToken ct)
    {
        await context.Database.BeginTransactionAsync(ct).ConfigureAwait(false);

        // Not composed over, so that "for update" stays on the statement itself.
        var rows = await context.Conditions
            .FromSql($"select * from rules.condition where id = {id} for update")
            .ToListAsync(ct)
            .ConfigureAwait(false);
        return rows.SingleOrDefault();
    }

    public async Task<IReadOnlyList<Condition>> LockSharedAsync(
        IReadOnlyCollection<string> ids, CancellationToken ct)
    {
        if (context.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("A shared condition lock needs the caller's transaction.");
        }

        string[] wanted = [.. ids];
        return await context.Conditions
            .FromSql($"select * from rules.condition where id = any({wanted}) order by id for share")
            .AsNoTracking()
            .ToListAsync(ct)
            .ConfigureAwait(false);
    }

    public async Task LockAsync(IReadOnlyCollection<string> ids, CancellationToken ct)
    {
        await context.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
        string[] wanted = [.. ids];
        _ = await context.Conditions
            .FromSql($"select * from rules.condition where id = any({wanted}) order by id for update")
            .AsNoTracking()
            .ToListAsync(ct)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<ConditionVersion>> GetVersionsAsync(string id, CancellationToken ct) =>
        await context.ConditionVersions.AsNoTracking()
            .Where(version => version.ConditionId == id)
            .OrderByDescending(version => version.Version)
            .ToListAsync(ct)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<ConditionVersion>> FindVersionsAsync(
        IReadOnlyCollection<string> conditionIds, CancellationToken ct) =>
        await context.ConditionVersions.AsNoTracking()
            .Where(version => conditionIds.Contains(version.ConditionId))
            .ToListAsync(ct)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<ConditionUsage>> GetUsagesAsync(string id, CancellationToken ct) =>
        await context.Database
            .SqlQuery<ConditionUsage>($"""
                select distinct rule_set.id as "RuleSetId", rule_set.name as "RuleSetName",
                    graphs.version as "Version", (node -> 'condition' ->> 'version')::int as "ConditionVersion",
                    graphs.status as "Status"
                from (
                    select rule_set_id, null::int as version, 'Draft' as status, graph from rules.rule_set_draft
                    union all
                    select rule_set_id, version, status, graph from rules.rule_set_version
                ) as graphs
                join rules.rule_set on rule_set.id = graphs.rule_set_id
                cross join lateral jsonb_array_elements(graphs.graph -> 'nodes') as node
                where node ->> 'type' = 'condition' and node -> 'condition' ->> 'id' = {id}
                order by "RuleSetName", "RuleSetId", "Version" desc nulls first, "ConditionVersion"
                """)
            .ToListAsync(ct)
            .ConfigureAwait(false);

    public async Task<IReadOnlyDictionary<string, int>> CountUsageAsync(CancellationToken ct)
    {
        var rows = await context.Database
            .SqlQuery<ConditionUsageCount>($"""
                select node -> 'condition' ->> 'id' as "Condition",
                    count(distinct graphs.rule_set_id)::int as "RuleSets"
                from (
                    select rule_set_id, graph from rules.rule_set_draft
                    union all
                    select rule_set_id, graph from rules.rule_set_version where status = 'Published'
                ) as graphs
                join rules.rule_set on rule_set.id = graphs.rule_set_id and rule_set.archived_at is null
                cross join lateral jsonb_array_elements(graphs.graph -> 'nodes') as node
                where node ->> 'type' = 'condition' and node -> 'condition' ->> 'id' is not null
                group by node -> 'condition' ->> 'id'
                """)
            .ToListAsync(ct)
            .ConfigureAwait(false);
        return rows.ToDictionary(row => row.Condition, row => row.RuleSets, StringComparer.Ordinal);
    }

    public void Add(Condition condition) => context.Conditions.Add(condition);

    public void Add(ConditionVersion version) => context.ConditionVersions.Add(version);

    public async Task<bool> TrySaveAsync(CancellationToken ct)
    {
        try
        {
            await context.SaveChangesAsync(ct).ConfigureAwait(false);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
        })
        {
            return false;
        }

        if (context.Database.CurrentTransaction is { } transaction)
        {
            await transaction.CommitAsync(ct).ConfigureAwait(false);
            await transaction.DisposeAsync().ConfigureAwait(false);
        }

        return true;
    }
}
