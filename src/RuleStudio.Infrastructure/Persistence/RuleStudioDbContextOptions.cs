using Microsoft.EntityFrameworkCore;

namespace RuleStudio.Infrastructure.Persistence;

/// <summary>The one way to configure <see cref="RuleStudioDbContext"/>.</summary>
public static class RuleStudioDbContextOptions
{
    private const string HistoryTable = "__ef_migrations_history";

    /// <summary>
    /// Uses PostgreSQL, with the migrations history in schema <c>rules</c>: <c>rules_migrator</c> owns that schema and
    /// may create nothing elsewhere.
    /// </summary>
    public static DbContextOptionsBuilder UseRuleStudioDatabase(
        this DbContextOptionsBuilder builder, string connectionString) =>
        builder.UseNpgsql(
            connectionString,
            npgsql => npgsql.MigrationsHistoryTable(HistoryTable, RuleStudioDbContext.Schema));
}
