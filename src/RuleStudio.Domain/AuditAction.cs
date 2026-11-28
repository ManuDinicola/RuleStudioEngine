namespace RuleStudio.Domain;

/// <summary>What an audit event records. The database stores the member name.</summary>
public enum AuditAction
{
    /// <summary>A rule set was created.</summary>
    RuleSetCreated,

    /// <summary>A draft was saved.</summary>
    DraftSaved,

    /// <summary>A draft was discarded.</summary>
    DraftDiscarded,

    /// <summary>A version was published.</summary>
    Published,

    /// <summary>A version was retired.</summary>
    Retired,

    /// <summary>A version was copied back into the draft.</summary>
    Restored,

    /// <summary>A rule set was archived.</summary>
    Archived,

    /// <summary>A rule set was imported.</summary>
    Imported,

    /// <summary>A condition was created.</summary>
    ConditionCreated,

    /// <summary>A condition version was saved.</summary>
    ConditionVersionCreated,

    /// <summary>A condition was archived.</summary>
    ConditionArchived,

    /// <summary>A test case was created.</summary>
    TestCaseCreated,

    /// <summary>A test case was updated.</summary>
    TestCaseUpdated,

    /// <summary>A test case was deleted.</summary>
    TestCaseDeleted,
}
