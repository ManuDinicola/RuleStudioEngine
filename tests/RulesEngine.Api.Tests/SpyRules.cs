using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using RulesEngine.Application.Ports.Driven;
using RulesEngine.Application.Rules;
using RulesEngine.Domain;

namespace RulesEngine.Api.Tests;

/// <summary>The real rules, recording each call. A test may replace what a rule does.</summary>
internal sealed class SpyRules
{
    private readonly ConcurrentQueue<string> _calls = new();

    public IReadOnlyList<string> Calls => [.. _calls];

    /// <summary>When set for a rule id, runs instead of the rule.</summary>
    public Dictionary<string, Func<CancellationToken, ValueTask<RuleOutcome>>> Replacements { get; } = [];

    /// <summary>When set, every lookup after startup throws it: a failure that is not a rule's.</summary>
    public Exception? FailLookups { get; set; }

    public IRuleRegistry Wrap(IRuleRegistry real) => new Registry(this, real);

    private sealed class Registry : IRuleRegistry
    {
        private readonly Dictionary<string, RuleDescriptor> _byId;
        private readonly SpyRules _spy;

        public Registry(SpyRules spy, IRuleRegistry real)
        {
            _spy = spy;
            Rules =
            [
                .. real.Rules.Select(rule => rule with
                {
                    InvokeAsync = (input, parameters, ct) =>
                    {
                        spy._calls.Enqueue(rule.Id);
                        return spy.Replacements.TryGetValue(rule.Id, out var replacement)
                            ? replacement(ct)
                            : rule.InvokeAsync(input, parameters, ct);
                    },
                }),
            ];
            _byId = Rules.ToDictionary(rule => rule.Id, StringComparer.Ordinal);
        }

        public IReadOnlyList<RuleDescriptor> Rules { get; }

        public bool TryGet(string id, [NotNullWhen(true)] out RuleDescriptor? rule) =>
            _spy.FailLookups is { } failure ? throw failure : _byId.TryGetValue(id, out rule);
    }
}
