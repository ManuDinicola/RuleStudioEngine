namespace RuleStudio.Domain;

/// <summary>The values of <see cref="GraphNode.Type"/>.</summary>
public static class GraphNodeTypes
{
    /// <summary>The single output of the graph.</summary>
    public const string Decision = "decision";

    /// <summary>A logical operator over the nodes connected to it.</summary>
    public const string Gate = "gate";

    /// <summary>A no-code condition.</summary>
    public const string Condition = "condition";

    /// <summary>A rule written in C#.</summary>
    public const string CodeRule = "codeRule";
}
