namespace RulesEngine.Infrastructure;

/// <summary>Result of loading the folder. The snapshot is null exactly when there are errors.</summary>
internal sealed record RuleSetLoad(RuleSetSnapshot? Snapshot, IReadOnlyList<RuleSetFileError> Errors);
