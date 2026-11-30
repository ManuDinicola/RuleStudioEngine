using System.Text.Json;

namespace RuleStudio.Domain;

/// <summary>An immutable version of a condition.</summary>
public sealed class ConditionVersion
{
    /// <summary>Id of the condition.</summary>
    public required string ConditionId { get; init; }

    /// <summary>Version number, from 1.</summary>
    public required int Version { get; init; }

    /// <summary>The <c>{ "match", "clauses" }</c> object.</summary>
    public required JsonElement Definition { get; init; }

    /// <summary>Optional comment on the change.</summary>
    public string? Comment { get; init; }

    /// <summary>When the version was saved.</summary>
    public required DateTimeOffset CreatedAt { get; init; }

    /// <summary>Who saved it.</summary>
    public required string CreatedBy { get; init; }
}
