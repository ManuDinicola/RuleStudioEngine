using RuleStudio.Application.Ports;
using RuleStudio.Application.RuleSets;

namespace RuleStudio.Application.ImportExport;

/// <summary>Exports versions in the SPEC 1 format (SPEC 2 section 11).</summary>
public sealed class ExportService(IRuleSetStore store)
{
    /// <summary>The version asked for, published or retired; without a number, the active one.</summary>
    public async Task<RuleSetResult<RuleSetExport>> ExportAsync(string id, int? version, CancellationToken ct)
    {
        if (RuleSetService.RefuseId<RuleSetExport>(id) is { } refused)
        {
            return refused;
        }

        if (await store.FindAsync(id, ct).ConfigureAwait(false) is not { } ruleSet)
        {
            return new RuleSetResult<RuleSetExport>(null, RuleSetError.NotFound);
        }

        var found = version is { } number
            ? await store.FindVersionAsync(id, number, ct).ConfigureAwait(false)
            : await store.FindActiveVersionAsync(id, ct).ConfigureAwait(false);
        return found is null
            ? new RuleSetResult<RuleSetExport>(
                null,
                RuleSetError.NotFound,
                version is null ? "The rule set has no active version." : "The rule set has no such version.")
            : new RuleSetResult<RuleSetExport>(
                new RuleSetExport(
                    id,
                    found.Version,
                    ruleSet.Description,
                    found.ContextSchema,
                    found.EvaluationMode,
                    found.Expression),
                RuleSetError.None);
    }
}
