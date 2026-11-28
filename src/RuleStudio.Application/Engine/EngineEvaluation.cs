namespace RuleStudio.Application.Engine;

/// <summary>
/// What an evaluation led to: <see cref="EngineDecision"/>, <see cref="EngineRuleFailure"/>,
/// <see cref="EngineContextInvalid"/> or <see cref="EngineExpressionInvalid"/>.
/// </summary>
public abstract record EngineEvaluation;
