using RuleStudio.Application.Graphs;
using RuleStudio.Domain;

namespace RuleStudio.Application.ImportExport;

/// <summary>A condition version an import has to create.</summary>
/// <param name="Pin">The condition and the number the new version gets.</param>
/// <param name="Definition">Its content.</param>
/// <param name="IsNewCondition">Whether the condition itself is created, with this as version 1.</param>
internal sealed record PlannedVersion(ConditionRef Pin, ConditionDefinition Definition, bool IsNewCondition);
