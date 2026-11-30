using System.Text.Json.Serialization;

namespace RulesEngine.Application.Validation;

/// <summary>One problem in a rule set or expression.</summary>
/// <param name="Location">Where the problem is, for example <c>expression.children[1].order</c>.</param>
/// <param name="Message">What is wrong.</param>
public sealed record ValidationError(string Location, string Message)
{
    /// <summary>Stable code that clients switch on; one of <see cref="ValidationCodes"/>.</summary>
    [JsonRequired]
    public string Code { get; init; } = ValidationCodes.DefinitionInvalid;

    /// <summary>Id of the node with the problem, when it is about a node that has one.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? NodeId { get; init; }
}
