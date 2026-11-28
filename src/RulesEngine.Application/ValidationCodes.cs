namespace RulesEngine.Application;

/// <summary>The codes of <see cref="ValidationError"/>. They are part of the API contract.</summary>
public static class ValidationCodes
{
    /// <summary>Every problem without a more specific code.</summary>
    public const string DefinitionInvalid = "definition-invalid";

    /// <summary>Two nodes of an expression have the same id.</summary>
    public const string NodeIdDuplicate = "node-id-duplicate";

    /// <summary>A rule node names a rule that is not registered.</summary>
    public const string RuleUnknown = "rule-unknown";

    /// <summary>A rule node's rule reads another context schema than the one of the expression.</summary>
    public const string RuleInputMismatch = "rule-input-mismatch";

    /// <summary>The parameters of a rule node are missing or invalid.</summary>
    public const string ParametersInvalid = "parameters-invalid";

    /// <summary>The expression is too deep or has too many nodes.</summary>
    public const string LimitsExceeded = "limits-exceeded";

    /// <summary>An 'and', 'or' or 'xor' node has fewer than two children.</summary>
    public const string GateMinInputs = "gate-min-inputs";

    /// <summary>A 'not' node does not have exactly one child.</summary>
    public const string NotSingleInput = "not-single-input";
}
