namespace RulesEngine.Domain;

/// <summary>Names the root input record of rules as a context schema.</summary>
/// <param name="id">Stable id, for example <c>loan-application</c>. Unique among all context schemas.</param>
/// <param name="name">Name shown to people, for example <c>Loan application</c>.</param>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, AllowMultiple = false, Inherited = false)]
public sealed class ContextSchemaAttribute(string id, string name) : Attribute
{
    /// <summary>Stable id of the context schema.</summary>
    public string Id { get; } = id;

    /// <summary>Name shown to people.</summary>
    public string Name { get; } = name;
}
