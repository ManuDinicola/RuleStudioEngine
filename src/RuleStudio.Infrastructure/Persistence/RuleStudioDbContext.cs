using Microsoft.EntityFrameworkCore;
using RuleStudio.Domain;

namespace RuleStudio.Infrastructure.Persistence;

/// <summary>
/// The Studio database, schema <c>rules</c> (SPEC 2 section 9). Configure it with
/// <see cref="RuleStudioDbContextOptions.UseRuleStudioDatabase"/>. Its migrations are applied by the migration bundle,
/// never by the application.
/// </summary>
public sealed class RuleStudioDbContext(DbContextOptions<RuleStudioDbContext> options) : DbContext(options)
{
    internal const string Schema = "rules";

    public DbSet<RuleSet> RuleSets => Set<RuleSet>();

    public DbSet<RuleSetDraft> Drafts => Set<RuleSetDraft>();

    public DbSet<RuleSetVersion> Versions => Set<RuleSetVersion>();

    public DbSet<Condition> Conditions => Set<Condition>();

    public DbSet<ConditionVersion> ConditionVersions => Set<ConditionVersion>();

    public DbSet<TestCase> TestCases => Set<TestCase>();

    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(RuleStudioDbContext).Assembly);
    }
}
