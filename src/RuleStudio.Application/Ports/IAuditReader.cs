using RuleStudio.Application.Audit;

namespace RuleStudio.Application.Ports;

/// <summary>The stored audit events.</summary>
public interface IAuditReader
{
    /// <summary>A page of the events that match, newest first; of two at the same time, the one written last.</summary>
    Task<AuditPage> ReadAsync(AuditFilter filter, int page, int pageSize, CancellationToken ct);
}
