namespace RulesEngine.Domain;

/// <summary>Operator of a group node.</summary>
public enum LogicalOperator
{
    /// <summary>True when all children are true.</summary>
    And,

    /// <summary>True when at least one child is true.</summary>
    Or,

    /// <summary>True when exactly one child is true.</summary>
    Xor,

    /// <summary>True when its single child is false.</summary>
    Not,
}
