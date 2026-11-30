using System.Text.Json;

namespace RuleStudio.Domain;

/// <summary>A record of who changed what, and when.</summary>
public sealed class AuditEvent
{
    /// <summary>Sequence number. The database assigns it.</summary>
    public long Id { get; init; }

    /// <summary>When it happened.</summary>
    public required DateTimeOffset OccurredAt { get; init; }

    /// <summary>Who did it.</summary>
    public required string Actor { get; init; }

    /// <summary>What was done.</summary>
    public required AuditAction Action { get; init; }

    /// <summary>The kind of thing it was done to.</summary>
    public required AuditEntityType EntityType { get; init; }

    /// <summary>Id of that thing.</summary>
    public required string EntityId { get; init; }

    /// <summary>The version concerned, when there is one.</summary>
    public int? EntityVersion { get; init; }

    /// <summary>Further facts. Never context data.</summary>
    public JsonElement? Details { get; init; }
}
