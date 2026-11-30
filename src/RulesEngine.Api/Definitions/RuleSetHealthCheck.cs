using Microsoft.Extensions.Diagnostics.HealthChecks;
using RulesEngine.Application.Ports.Driven;

namespace RulesEngine.Api.Definitions;

/// <summary>
/// Ready once the rule sets have been loaded. A later load that fails keeps the previous snapshot, so the service stays
/// ready. A load that finds an invalid version still counts: only that version is unavailable.
/// </summary>
internal sealed class RuleSetHealthCheck(IRuleSetProvider ruleSets) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default) =>
        Task.FromResult(ruleSets.IsLoaded
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy("No rule-set snapshot is loaded."));
}
