namespace RulesEngine.Application;

/// <summary>One problem in a rule set or expression.</summary>
/// <param name="Location">Where the problem is, for example <c>expression.children[1].order</c>.</param>
/// <param name="Message">What is wrong.</param>
public sealed record ValidationError(string Location, string Message);
