namespace RuleStudio.Domain;

/// <summary>The state of a published version. The database stores the member name.</summary>
public enum RuleSetVersionStatus
{
    /// <summary>The engine serves it; the highest such version is the active one.</summary>
    Published,

    /// <summary>The engine no longer serves it.</summary>
    Retired,
}
