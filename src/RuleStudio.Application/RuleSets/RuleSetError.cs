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

    /// <summary>A test case does not give what is expected, so the draft cannot be published.</summary>
    TestsFailed,

    /// <summary>The rule set has no test case, so it cannot be published.</summary>
    TestsRequired,

    /// <summary>The user was the last to edit the draft, so someone else has to publish it.</summary>
    FourEyesRequired,

    /// <summary>The definition cannot be imported.</summary>
    ImportInvalid,
}
