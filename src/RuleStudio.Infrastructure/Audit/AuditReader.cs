using Microsoft.EntityFrameworkCore;
using RuleStudio.Application.Audit;
using RuleStudio.Application.Ports;
using RuleStudio.Infrastructure.Persistence;

namespace RuleStudio.Infrastructure.Audit;

internal sealed class AuditReader(RuleStudioDbContext context) : IAuditReader
{
    public async Task<AuditPage> ReadAsync(AuditFilter filter, int page, int pageSize, CancellationToken ct)
    {
        var events = context.AuditEvents.AsNoTracking();
        if (filter.EntityType is { } entityType)
        {
            events = events.Where(item => item.EntityType == entityType);
        }

        if (filter.EntityId is { } entityId)
        {
            events = events.Where(item => item.EntityId == entityId);
        }

        if (filter.Actor is { } actor)
        {
            events = events.Where(item => item.Actor == actor);
        }

        if (filter.From is { } from)
        {
            events = events.Where(item => item.OccurredAt >= from);
        }

        if (filter.To is { } to)
        {
            events = events.Where(item => item.OccurredAt <= to);
        }

        var total = await events.CountAsync(ct).ConfigureAwait(false);

        // A page far past the end must not overflow.
        var skip = (int)Math.Min((long)(page - 1) * pageSize, int.MaxValue);
        var rows = await events
            .OrderByDescending(item => item.OccurredAt)
            .ThenByDescending(item => item.Id)
            .Skip(skip)
            .Take(pageSize)
            .ToListAsync(ct)
            .ConfigureAwait(false);
        return new AuditPage(
            [
                .. rows.Select(item => new AuditItem(
                    item.Id,
                    item.OccurredAt,
                    item.Actor,
                    item.Action.ToString(),
                    item.EntityType.ToString(),
                    item.EntityId,
                    item.EntityVersion,
                    item.Details)),
            ],
            total,
            page,
            pageSize);
    }
}
