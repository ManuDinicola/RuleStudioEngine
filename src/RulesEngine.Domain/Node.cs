namespace RulesEngine.Domain;

/// <summary>A node of an expression tree.</summary>
/// <param name="Order">Running order among siblings. Ignored on the root.</param>
public abstract record Node(int Order);
