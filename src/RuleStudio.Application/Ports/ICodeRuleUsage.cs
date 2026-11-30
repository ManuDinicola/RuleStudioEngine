using RuleStudio.Application.Engine;

namespace RuleStudio.Application.Ports;

/// <summary>Where C# rules are used.</summary>
public interface ICodeRuleUsage
{
    /// <summary>The usage count of each used rule, by rule id; a rule that is not used has no entry.</summary>
    Task<IReadOnlyDictionary<string, int>> CountAsync(CancellationToken ct);
}
