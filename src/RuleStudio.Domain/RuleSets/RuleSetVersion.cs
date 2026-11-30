using System.Text.Json;

namespace RuleStudio.Domain;

/// <summary>A published snapshot of a rule set. Only its retirement ever changes.</summary>
public sealed class RuleSetVersion
{
    /// <summary>Id of the rule set.</summary>
    public required string RuleSetId { get; init; }

    /// <summary>Version number, from 1. Numbers are never reused.</summary>
    public required int Version { get; init; }

    /// <summary>Id of the context schema.</summary>
    public required string ContextSchema { get; init; }

    /// <summary>Evaluation mode by its engine name: <c>ShortCircuit</c> or <c>Full</c>.</summary>
    public required string EvaluationMode { get; init; }

    /// <summary>The expression in the engine format, with conditions inlined.</summary>
    public required JsonElement Expression { get; init; }

    /// <summary>The canvas graph it was published from, for display, diff and restore.</summary>
    public required CanvasGraph Graph { get; init; }

    /// <summary>Whether the version is published or retired.</summary>
    public required RuleSetVersionStatus Status { get; set; }

    /// <summary>Why it was published.</summary>
    public required string Comment { get; init; }

    /// <summary>When it was published.</summary>
    public required DateTimeOffset PublishedAt { get; init; }

    /// <summary>Who published it.</summary>
    public required string PublishedBy { get; init; }

    /// <summary>When it was retired, or <see langword="null"/> while it is published.</summary>
    public DateTimeOffset? RetiredAt { get; set; }

    /// <summary>Who retired it.</summary>
    public string? RetiredBy { get; set; }
}
