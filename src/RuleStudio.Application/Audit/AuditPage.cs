namespace RuleStudio.Application.Audit;

/// <summary>A page of audit events, newest first.</summary>
/// <param name="Items">The events of the page.</param>
/// <param name="Total">How many events match, on all pages.</param>
/// <param name="Page">The page, from 1.</param>
/// <param name="PageSize">Events per page.</param>
public sealed record AuditPage(IReadOnlyList<AuditItem> Items, int Total, int Page, int PageSize);
