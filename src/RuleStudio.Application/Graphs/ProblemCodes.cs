namespace RuleStudio.Application.Graphs;

/// <summary>The problem codes raised by Studio itself (SPEC 2 section 6.8).</summary>
public static class ProblemCodes
{
    /// <summary>The graph or definition is malformed, or breaks a rule that has no code of its own.</summary>
    public const string DefinitionInvalid = "definition-invalid";

    /// <summary>The decision has no input.</summary>
    public const string DecisionNoInput = "decision-no-input";

    /// <summary>An AND, OR or XOR gate has fewer than 2 inputs.</summary>
    public const string GateMinInputs = "gate-min-inputs";

    /// <summary>A NOT gate does not have exactly 1 input.</summary>
    public const string NotSingleInput = "not-single-input";

    /// <summary>A node is not connected to the decision.</summary>
    public const string NodeDetached = "node-detached";

    /// <summary>A node is part of a cycle.</summary>
    public const string GraphCycle = "graph-cycle";

    /// <summary>A node has more than one output edge.</summary>
    public const string NodeMultipleOutputs = "node-multiple-outputs";

    /// <summary>The expression built from the graph is too deep.</summary>
    public const string LimitsExceeded = "limits-exceeded";

    /// <summary>A condition node pins a condition version that does not exist.</summary>
    public const string ConditionUnknown = "condition-unknown";

    /// <summary>A code rule is deprecated. A warning.</summary>
    public const string RuleDeprecated = "rule-deprecated";

    /// <summary>A condition has a newer version than the one a node pins. A warning.</summary>
    public const string ConditionOutdated = "condition-outdated";

    /// <summary>The rule set has no test cases. A warning.</summary>
    public const string NoTestCases = "no-test-cases";
}
