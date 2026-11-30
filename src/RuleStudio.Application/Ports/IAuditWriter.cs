using System.Text.Json;
using RuleStudio.Application.Audit;
using RuleStudio.Domain;

namespace RuleStudio.Application.Ports;

/// <summary>Records changes in the audit log, with the current user as the actor.</summary>
public interface IAuditWriter
{
    /// <summary>
    /// Adds an audit event to the unit of work of the change it records. Nothing is written here: the next save stores
    /// the event with the change, in one transaction, or neither.
    /// </summary>
    /// <param name="action">What was done.</param>
    /// <param name="entityType">The kind of thing it was done to.</param>
    /// <param name="entityId">Id of that thing.</param>
    /// <param name="version">The version concerned, when there is one.</param>
    /// <param name="details">Further facts. Never context data.</param>
    void Add(
        AuditAction action,
        AuditEntityType entityType,
        string entityId,
        int? version = null,
        JsonElement? details = null);
}
