namespace RulesEngine.Application.Contexts;

/// <summary>Result of binding a context.</summary>
/// <param name="Inputs">One instance per input type. Empty when there are errors.</param>
/// <param name="Errors">Every problem found.</param>
public sealed record ContextBinding(IReadOnlyDictionary<Type, object> Inputs, IReadOnlyList<ContextError> Errors);
