namespace RuleStudio.Domain;

/// <summary>The header of a rule set. Its content lives in the draft and in the versions.</summary>
public sealed class RuleSet
{
    /// <summary>Rule set id, a <see cref="Slug"/>.</summary>
    public required string Id { get; init; }

    /// <summary>Display name.</summary>
    public required string Name { get; set; }

    /// <summary>Optional description.</summary>
    public string? Description { get; set; }

    /// <summary>Id of the context schema the rule set is built on.</summary>
    public required string ContextSchema { get; init; }

    /// <summary>When the rule set was created.</summary>
    public required DateTimeOffset CreatedAt { get; init; }

    /// <summary>Who created it.</summary>
    public required string CreatedBy { get; init; }

    /// <summary>When the rule set was archived, or <see langword="null"/> while it is in use.</summary>
    public DateTimeOffset? ArchivedAt { get; set; }

    /// <summary>Who archived it.</summary>
    public string? ArchivedBy { get; set; }
}
