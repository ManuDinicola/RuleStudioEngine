namespace RulesEngine.Domain;

/// <summary>Makes a rule class available under a stable id.</summary>
/// <param name="id">Stable id, for example <c>applicant.minimum-age</c>.</param>
/// <param name="description">What the rule checks.</param>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class RuleAttribute(string id, string description) : Attribute
{
    /// <summary>Stable id of the rule.</summary>
    public string Id { get; } = id;

    /// <summary>What the rule checks.</summary>
    public string Description { get; } = description;

    /// <summary>Name shown to people. The id is shown when it is not set or blank.</summary>
    public string? DisplayName { get; set; }

    /// <summary>Whether the rule should no longer be used in new rule sets. It still runs.</summary>
    public bool Deprecated { get; set; }
}
