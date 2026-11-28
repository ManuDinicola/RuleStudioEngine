using System.Collections.Concurrent;

namespace RuleStudio.Application.Publishing;

/// <summary>What the engine said about published versions, for 60 seconds. One instance for the application.</summary>
public sealed class BrokenVersionCache(TimeProvider time)
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(60);

    private readonly ConcurrentDictionary<(string RuleSetId, int Version), (bool Broken, long At)> _answers = new();

    /// <summary>Whether the version was broken when last asked, or nothing when that was too long ago.</summary>
    public bool? Find(string ruleSetId, int version) =>
        _answers.TryGetValue((ruleSetId, version), out var answer) && time.GetElapsedTime(answer.At) < Lifetime
            ? answer.Broken
            : null;

    /// <summary>Keeps an answer.</summary>
    public void Set(string ruleSetId, int version, bool broken) =>
        _answers[(ruleSetId, version)] = (broken, time.GetTimestamp());
}
