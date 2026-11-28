using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace RuleStudio.Infrastructure.Persistence;

/// <summary>
/// Creates the context for <c>dotnet ef</c> and the migration bundle, so neither starts the application. Adding a
/// migration needs no database. The bundle takes its connection from <c>--connection</c> or, without it, from the
/// environment variable <c>ConnectionStrings__RuleStudio</c>.
/// </summary>
internal sealed class RuleStudioDbContextFactory : IDesignTimeDbContextFactory<RuleStudioDbContext>
{
    public RuleStudioDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<RuleStudioDbContext>();
        options.UseRuleStudioDatabase(
            Environment.GetEnvironmentVariable("ConnectionStrings__RuleStudio") ?? "Host=localhost;Database=rules");
        return new RuleStudioDbContext(options.Options);
    }
}
