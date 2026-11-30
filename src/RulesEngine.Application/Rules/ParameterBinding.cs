namespace RulesEngine.Application.Rules;

/// <summary>Result of binding a rule node's parameters.</summary>
/// <param name="Value">The bound parameters; null exactly when there are errors.</param>
/// <param name="Errors">Every problem found.</param>
public sealed record ParameterBinding(object? Value, IReadOnlyList<string> Errors);
