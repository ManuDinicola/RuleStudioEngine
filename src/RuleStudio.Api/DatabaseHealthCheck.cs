using Microsoft.Extensions.Diagnostics.HealthChecks;
using RuleStudio.Infrastructure.Persistence;

namespace RuleStudio.Api;

/// <summary>Ready when Studio can connect to its database.</summary>
internal sealed class DatabaseHealthCheck(RuleStudioDbContext database) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default) =>
        await database.Database.CanConnectAsync(cancellationToken).ConfigureAwait(false)
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy("The database cannot be reached.");
}
