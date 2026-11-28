namespace RuleStudio.Application.RuleSets;

/// <summary>Why a rule set operation was refused.</summary>
public enum RuleSetError
{
    /// <summary>It was not refused.</summary>
    None,

    /// <summary>The input cannot be used.</summary>
    Invalid,

    /// <summary>There is no such rule set or draft.</summary>
    NotFound,

    /// <summary>The state of the rule set does not allow it.</summary>
    Conflict,

    /// <summary>The draft was changed by someone else.</summary>
    DraftConflict,

    /// <summary>The graph has errors, so it cannot be run.</summary>
    GraphInvalid,

    /// <summary>The engine rejects the context.</summary>
    ContextInvalid,
}
