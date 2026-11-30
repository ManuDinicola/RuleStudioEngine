using RulesEngine.Application.Validation;

namespace RulesEngine.Infrastructure.Postgres;

/// <summary>A published version that failed validation, for example because a rule it uses was removed.</summary>
internal sealed record InvalidRuleSetVersion(string Id, int Version, IReadOnlyList<ValidationError> Errors);
