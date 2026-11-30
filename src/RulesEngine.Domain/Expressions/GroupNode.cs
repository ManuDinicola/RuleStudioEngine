namespace RulesEngine.Domain;

/// <summary>Combines child nodes with a logical operator.</summary>
public sealed record GroupNode : Node
{
    /// <summary>Creates a group and stores its children sorted by their order.</summary>
    /// <param name="order">Running order among siblings.</param>
    /// <param name="logicalOperator">Operator that combines the children.</param>
    /// <param name="children">Two or more children, or exactly one for <see cref="LogicalOperator.Not"/>.</param>
    /// <exception cref="ArgumentException">Wrong child count or duplicate sibling order.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Undefined operator.</exception>
    public GroupNode(int order, LogicalOperator logicalOperator, IReadOnlyList<Node> children)
        : base(order)
    {
        ArgumentNullException.ThrowIfNull(children);

        if (!Enum.IsDefined(logicalOperator))
        {
            throw new ArgumentOutOfRangeException(nameof(logicalOperator), logicalOperator, "Undefined operator.");
        }

        var hasValidCount = logicalOperator == LogicalOperator.Not ? children.Count == 1 : children.Count >= 2;
        if (!hasValidCount)
        {
            throw new ArgumentException(
                $"Operator '{logicalOperator}' cannot have {children.Count} children.", nameof(children));
        }

        if (children.Any(child => child is null))
        {
            throw new ArgumentException("A child node cannot be null.", nameof(children));
        }

        Node[] sorted = [.. children.OrderBy(child => child.Order)];
        if (sorted.DistinctBy(child => child.Order).Count() != sorted.Length)
        {
            throw new ArgumentException("Sibling nodes must have unique order values.", nameof(children));
        }

        Operator = logicalOperator;
        Children = Array.AsReadOnly(sorted);
    }

    /// <summary>Operator that combines the children.</summary>
    public LogicalOperator Operator { get; }

    /// <summary>Children in ascending order.</summary>
    public IReadOnlyList<Node> Children { get; }
}
