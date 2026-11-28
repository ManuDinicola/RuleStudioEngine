using RuleStudio.Domain;

namespace RuleStudio.Application.Audit;

/// <summary>Which audit events to read. A member that is <see langword="null"/> does not filter.</summary>
/// <param name="EntityType">The kind of entity.</param>
/// <param name="EntityId">The entity, matched as it is.</param>
/// <param name="Actor">Who did it, matched as it is.</param>
/// <param name="From">The earliest time, included.</param>
/// <param name="To">The latest time, included.</param>
public sealed record AuditFilter(
    AuditEntityType? EntityType, string? EntityId, string? Actor, DateTimeOffset? From, DateTimeOffset? To);
