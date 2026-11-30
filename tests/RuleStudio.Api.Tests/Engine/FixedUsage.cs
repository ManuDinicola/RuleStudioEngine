using RuleStudio.Application.Engine;
using RuleStudio.Application.Ports;

namespace RuleStudio.Api.Tests.Engine;

internal sealed class FixedUsage(Dictionary<string, int> counts) : ICodeRuleUsage
{
    public Task<IReadOnlyDictionary<string, int>> CountAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyDictionary<string, int>>(counts);
}
