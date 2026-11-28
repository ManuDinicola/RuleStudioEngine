namespace RuleStudio.Application.Audit;

/// <summary>A request for audit events, as the caller sent it. A missing or empty filter does not filter.</summary>
/// <param name="EntityType"><c>RuleSet</c>, <c>Condition</c> or <c>TestCase</c>.</param>
/// <param name="EntityId">The entity.</param>
/// <param name="Actor">Who did it.</param>
/// <param name="From">The earliest time, included.</param>
/// <param name="To">The latest time, included.</param>
/// <param name="Page">The page, from 1.</param>
/// <param name="PageSize">Events per page, 1 to <see cref="AuditService.MaxPageSize"/>.</param>
public sealed record AuditQuery(
    string? EntityType,
    string? EntityId,
    string? Actor,
    DateTimeOffset? From,
    DateTimeOffset? To,
    int Page,
    int PageSize);
