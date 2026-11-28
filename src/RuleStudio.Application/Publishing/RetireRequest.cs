namespace RuleStudio.Application.Publishing;

/// <summary>Why a version is retired.</summary>
/// <param name="Comment">At least 5 characters.</param>
public sealed record RetireRequest(string? Comment);
