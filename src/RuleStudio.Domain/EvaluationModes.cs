namespace RuleStudio.Domain;

/// <summary>The values of <see cref="CanvasGraph.EvaluationMode"/>, by their engine names.</summary>
public static class EvaluationModes
{
    /// <summary>Stop as soon as the result of a gate is known.</summary>
    public const string ShortCircuit = "ShortCircuit";

    /// <summary>Evaluate every node.</summary>
    public const string Full = "Full";

    /// <summary>Whether a value is one of the evaluation modes. The comparison is ordinal.</summary>
    /// <param name="value">The value to check.</param>
    /// <returns><see langword="true"/> for <c>ShortCircuit</c> and <c>Full</c>.</returns>
    public static bool IsValid(string? value) => value is ShortCircuit or Full;
}
