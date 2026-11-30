using RulesEngine.Application.Validation;

namespace RulesEngine.Application.Definitions;

/// <summary>Result of reading an expression.</summary>
/// <param name="Root">The definition, with unreadable parts marked so validation can still run.</param>
/// <param name="Errors">Every format problem.</param>
public sealed record ExpressionRead(NodeDefinition Root, IReadOnlyList<ValidationError> Errors);
