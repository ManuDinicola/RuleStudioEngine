using RulesEngine.Infrastructure.RuleSets;

namespace RulesEngine.Infrastructure.Files;

/// <summary>Result of loading the folder. The snapshot is null exactly when there are errors.</summary>
/// <param name="Snapshot">The loaded rule sets.</param>
/// <param name="Errors">Every problem found.</param>
/// <param name="CouldNotRead">The folder or a file could not be read, which may be temporary.</param>
internal sealed record RuleSetLoad(
    RuleSetSnapshot? Snapshot, IReadOnlyList<RuleSetFileError> Errors, bool CouldNotRead = false);
