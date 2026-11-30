using RulesEngine.Domain;

namespace RulesEngine.Application.Evaluation;

/// <summary>Runs one registered rule without knowing its input and parameter types.</summary>
/// <param name="input">An instance of the rule's input type.</param>
/// <param name="parameters">An instance of the rule's parameter type.</param>
/// <param name="ct">Cancellation token.</param>
public delegate ValueTask<RuleOutcome> RuleInvocation(object input, object parameters, CancellationToken ct);
