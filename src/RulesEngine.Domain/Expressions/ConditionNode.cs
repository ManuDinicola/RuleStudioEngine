using System.Globalization;

namespace RulesEngine.Domain;

/// <summary>A leaf node: a pinned version of a no-code condition, compiled against the context schema.</summary>
/// <param name="Order">Running order among siblings.</param>
/// <param name="ConditionId">Stable id of the condition.</param>
/// <param name="Version">Version of the condition.</param>
/// <param name="Condition">The compiled clauses.</param>
public sealed record ConditionNode(int Order, string ConditionId, int Version, ICondition Condition) : Node(Order)
{
    /// <summary>Stable id of the condition.</summary>
    public string ConditionId { get; init; } =
        ConditionId ?? throw new ArgumentNullException(nameof(ConditionId));

    /// <summary>The compiled clauses.</summary>
    public ICondition Condition { get; init; } = Condition ?? throw new ArgumentNullException(nameof(Condition));

    /// <summary>The name of the node in the trace: <c>&lt;id&gt;@&lt;version&gt;</c>.</summary>
    public string Name => string.Create(CultureInfo.InvariantCulture, $"{ConditionId}@{Version}");
}
