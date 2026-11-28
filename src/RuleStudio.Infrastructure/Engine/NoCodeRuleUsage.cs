using RuleStudio.Application.Engine;

namespace RuleStudio.Infrastructure.Engine;

/// <summary>Stands in until rule sets are stored through Studio: no rule is used.</summary>
internal sealed class NoCodeRuleUsage : ICodeRuleUsage
{
    public Task<IReadOnlyDictionary<string, int>> CountAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyDictionary<string, int>>(new Dictionary<string, int>());
}
