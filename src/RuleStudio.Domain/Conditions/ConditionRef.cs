namespace RuleStudio.Domain;

/// <summary>A pinned condition version.</summary>
/// <param name="Id">Condition id.</param>
/// <param name="Version">Condition version.</param>
public sealed record ConditionRef(string Id, int Version);
