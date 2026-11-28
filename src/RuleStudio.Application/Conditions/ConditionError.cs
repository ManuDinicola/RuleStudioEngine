namespace RuleStudio.Application.Conditions;

/// <summary>Why a condition operation was refused.</summary>
public enum ConditionError
{
    /// <summary>It was not refused.</summary>
    None,

    /// <summary>The input cannot be used.</summary>
    Invalid,

    /// <summary>There is no such condition.</summary>
    NotFound,

    /// <summary>The state does not allow it.</summary>
    Conflict,

    /// <summary>The engine rejects the definition.</summary>
    DefinitionInvalid,

    /// <summary>The context of a quick test does not fit the context schema.</summary>
    ContextInvalid,
}
