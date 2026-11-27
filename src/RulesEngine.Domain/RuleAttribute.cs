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
}
