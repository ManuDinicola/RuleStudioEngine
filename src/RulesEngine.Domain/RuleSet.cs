namespace RulesEngine.Domain;

/// <summary>A named, versioned expression.</summary>
/// <param name="Id">Rule set id.</param>
/// <param name="Version">Rule set version.</param>
/// <param name="Description">Optional description.</param>
/// <param name="Mode">Default evaluation mode.</param>
/// <param name="Root">Root of the expression tree.</param>
public sealed record RuleSet(string Id, int Version, string? Description, EvaluationMode Mode, Node Root);
