namespace RulesEngine.Application.Definitions;

/// <summary>A node of an expression as written, before validation.</summary>
/// <param name="Location">Where the node is in its source, for error messages.</param>
/// <param name="Order">Running order among siblings, when one was given.</param>
public abstract record NodeDefinition(string Location, int? Order)
{
    /// <summary>Id of the node; null when none was given, or when the reader already reported it.</summary>
    public string? Id { get; init; }

    /// <summary>An order was given but could not be read, and that was already reported.</summary>
    public bool OrderIsUnreadable { get; init; }
}
