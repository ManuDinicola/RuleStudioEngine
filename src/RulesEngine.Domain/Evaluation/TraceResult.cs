namespace RulesEngine.Domain;

/// <summary>Outcome of a node in a trace.</summary>
public enum TraceResult
{
    /// <summary>The node evaluated to true.</summary>
    Satisfied,

    /// <summary>The node evaluated to false.</summary>
    NotSatisfied,

    /// <summary>The node was not evaluated because of short-circuiting.</summary>
    Skipped,
}
