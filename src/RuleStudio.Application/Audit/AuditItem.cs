using System.Text.Json;
using System.Text.Json.Serialization;

namespace RuleStudio.Application.Audit;

/// <summary>One audit event.</summary>
/// <param name="Id">Number of the event; later events have higher ones.</param>
/// <param name="OccurredAt">When it happened.</param>
/// <param name="Actor">Who did it.</param>
/// <param name="Action">What was done, such as <c>Published</c>.</param>
/// <param name="EntityType"><c>RuleSet</c>, <c>Condition</c> or <c>TestCase</c>.</param>
/// <param name="EntityId">The entity.</param>
/// <param name="EntityVersion">The version it was about, if any.</param>
/// <param name="Details">More about it, such as a comment. Never context data.</param>
public sealed record AuditItem(
    long Id,
    DateTimeOffset OccurredAt,
    string Actor,
    string Action,
    string EntityType,
    string EntityId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? EntityVersion,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] JsonElement? Details);
