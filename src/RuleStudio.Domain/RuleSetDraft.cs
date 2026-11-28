namespace RuleStudio.Domain;

/// <summary>The one working copy of a rule set. It can be saved with errors.</summary>
public sealed class RuleSetDraft
{
    /// <summary>Id of the rule set.</summary>
    public required string RuleSetId { get; init; }

    /// <summary>The canvas graph.</summary>
    public required CanvasGraph Graph { get; set; }

    /// <summary>The version the draft started from, or <see langword="null"/> when it started empty.</summary>
    public int? BasedOnVersion { get; set; }

    /// <summary>When the draft was last saved.</summary>
    public required DateTimeOffset UpdatedAt { get; set; }

    /// <summary>Who last saved it.</summary>
    public required string UpdatedBy { get; set; }

    /// <summary>
    /// Concurrency token behind the ETag. The database assigns it (PostgreSQL <c>xmin</c>) on every write.
    /// </summary>
    public uint Version { get; set; }
}
