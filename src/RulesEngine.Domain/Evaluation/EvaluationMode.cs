namespace RulesEngine.Domain;

/// <summary>How much of an expression is evaluated.</summary>
public enum EvaluationMode
{
    /// <summary>Stop as soon as a group's result is known.</summary>
    ShortCircuit,

    /// <summary>Evaluate every node.</summary>
    Full,
}
