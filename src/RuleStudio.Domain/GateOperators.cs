namespace RuleStudio.Domain;

/// <summary>The values of <see cref="GraphNode.Operator"/> on a gate. They are also the engine's group kinds.</summary>
public static class GateOperators
{
    /// <summary>True when every input is true.</summary>
    public const string And = "and";

    /// <summary>True when at least one input is true.</summary>
    public const string Or = "or";

    /// <summary>True when exactly one input is true.</summary>
    public const string Xor = "xor";

    /// <summary>True when its single input is false.</summary>
    public const string Not = "not";

    /// <summary>Whether a value is one of the gate operators. The comparison is ordinal.</summary>
    /// <param name="value">The value to check.</param>
    /// <returns><see langword="true"/> for <c>and</c>, <c>or</c>, <c>xor</c> and <c>not</c>.</returns>
    public static bool IsValid(string? value) => value is And or Or or Xor or Not;
}
