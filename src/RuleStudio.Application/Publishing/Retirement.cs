namespace RuleStudio.Application.Publishing;

/// <summary>The outcome of retiring a version.</summary>
/// <param name="ActiveVersion">The version that is active now, if any: the highest that is still published.</param>
public sealed record Retirement(int? ActiveVersion);
