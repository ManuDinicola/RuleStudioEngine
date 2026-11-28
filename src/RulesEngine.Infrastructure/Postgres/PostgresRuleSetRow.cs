namespace RulesEngine.Infrastructure.Postgres;

/// <summary>One published version as the engine query returns it.</summary>
internal sealed record PostgresRuleSetRow(
    string Id, int Version, string? Description, string ContextSchema, string EvaluationMode, string Expression);
