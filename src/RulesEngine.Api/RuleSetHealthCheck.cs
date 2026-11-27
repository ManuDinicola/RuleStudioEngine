using Microsoft.Extensions.Diagnostics.HealthChecks;
using RulesEngine.Application;

namespace RulesEngine.Api;

/// <summary>
/// Ready once a valid snapshot is loaded; a loaded snapshot always holds at least one rule set. A reload that fails
/// keeps the previous snapshot, so the service stays ready.
/// </summary>
internal sealed class RuleSetHealthCheck(IRuleSetProvider ruleSets) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default) =>
        Task.FromResult(ruleSets.RuleSets.Count > 0
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy("No rule-set snapshot is loaded."));
}
