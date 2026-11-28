namespace RuleStudio.Domain;

/// <summary>The kind of thing an audit event is about. The database stores the member name.</summary>
public enum AuditEntityType
{
    /// <summary>A rule set, its draft or one of its versions.</summary>
    RuleSet,

    /// <summary>A condition or one of its versions.</summary>
    Condition,

    /// <summary>A test case.</summary>
    TestCase,
}
