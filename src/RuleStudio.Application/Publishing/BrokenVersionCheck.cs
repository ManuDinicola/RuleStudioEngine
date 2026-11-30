using System.Text.Json.Nodes;
using RuleStudio.Application.Engine;
using RuleStudio.Application.Ports;
using RuleStudio.Application.RuleSets;
using RuleStudio.Domain;

namespace RuleStudio.Application.Publishing;

/// <summary>
/// Which published versions are broken: the engine rejects their expression, for example because a code rule they use
/// was removed.
/// </summary>
public sealed class BrokenVersionCheck(IRuleSetStore store, IEngineClient engine, BrokenVersionCache cache)
{
    /// <summary>
    /// The numbers of the broken versions among these. Retired versions are not asked about. A version the engine
    /// cannot be asked about does not count as broken; once the engine does not answer, it is not asked again in this
    /// call.
    /// </summary>
    public async Task<IReadOnlySet<int>> FindAsync(
        string ruleSetId, IReadOnlyList<RuleSetVersionSummary> versions, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(versions);
        var broken = new HashSet<int>();
        var unavailable = false;
        foreach (var summary in versions.Where(version => version.Status == RuleSetVersionStatus.Published))
        {
            var known = cache.Find(ruleSetId, summary.Version);
            if (known is null && !unavailable)
            {
                try
                {
                    known = await AskAsync(ruleSetId, summary.Version, ct).ConfigureAwait(false);
                }
                catch (EngineUnavailableException)
                {
                    unavailable = true;
                }
                catch (EngineRequestTooLargeException)
                {
                    // It cannot be asked, so nothing is known.
                }
            }

            if (known == true)
            {
                broken.Add(summary.Version);
            }
        }

        return broken;
    }

    private async Task<bool?> AskAsync(string ruleSetId, int number, CancellationToken ct)
    {
        if (await store.FindVersionAsync(ruleSetId, number, ct).ConfigureAwait(false) is not { } version)
        {
            return null;
        }

        var definition = new EngineRuleSetDefinition(
            ruleSetId,
            number,
            version.ContextSchema,
            version.EvaluationMode,
            JsonObject.Create(version.Expression)!);
        var problems = await engine.ValidateAsync(definition, ct).ConfigureAwait(false);
        cache.Set(ruleSetId, number, problems.Count > 0);
        return problems.Count > 0;
    }
}
