using RuleStudio.Domain;

namespace RuleStudio.Application.ImportExport;

/// <summary>A stored condition and its versions.</summary>
internal sealed record ExistingCondition(Condition Header, IReadOnlyList<ConditionVersion> Versions);
