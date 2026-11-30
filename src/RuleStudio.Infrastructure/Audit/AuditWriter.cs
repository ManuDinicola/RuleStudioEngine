using System.Text.Json;
using RuleStudio.Application;
using RuleStudio.Application.Audit;
using RuleStudio.Application.Ports;
using RuleStudio.Domain;
using RuleStudio.Infrastructure.Persistence;

namespace RuleStudio.Infrastructure.Audit;

// The event is saved by the request's DbContext, so with the change it records.
internal sealed class AuditWriter(RuleStudioDbContext context, ICurrentUser user, TimeProvider time) : IAuditWriter
{
    public void Add(
        AuditAction action,
        AuditEntityType entityType,
        string entityId,
        int? version = null,
        JsonElement? details = null) =>
        context.AuditEvents.Add(new AuditEvent
        {
            OccurredAt = time.GetUtcNow(),
            Actor = user.Name,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            EntityVersion = version,
            Details = details,
        });
}
