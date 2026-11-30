using RulesEngine.Infrastructure.RuleSets;

namespace RulesEngine.Infrastructure.Postgres;

/// <summary>One load from the database.</summary>
/// <param name="Snapshot">The valid versions, with the invalid ones marked unavailable.</param>
/// <param name="Invalid">The versions that failed validation, with their errors.</param>
internal sealed record PostgresRuleSetLoad(RuleSetSnapshot Snapshot, IReadOnlyList<InvalidRuleSetVersion> Invalid);
