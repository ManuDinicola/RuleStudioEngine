namespace RulesEngine.Domain;

/// <summary>A node of an expression tree.</summary>
/// <param name="Order">Running order among siblings. Ignored on the root.</param>
public abstract record Node(int Order)
{
    /// <summary>Optional id given by the author, unique within the expression.</summary>
    public string? Id { get; init; }
}
