namespace RuleStudio.Domain;

/// <summary>A point on the canvas.</summary>
/// <param name="X">Distance to the right.</param>
/// <param name="Y">Distance down.</param>
public sealed record GraphPosition(double X, double Y);
