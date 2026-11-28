using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace RuleStudio.Infrastructure.Persistence;

/// <summary>The one way to configure <see cref="RuleStudioDbContext"/>.</summary>
public static class RuleStudioDbContextOptions
{
    private const string HistoryTable = "__ef_migrations_history";

    /// <summary>
    /// Uses PostgreSQL, with the migrations history in schema <c>rules</c>: <c>rules_migrator</c> owns that schema and
    /// may create nothing elsewhere. Error detail is always off, whatever the connection string says: it quotes row
    /// values, test contexts among them, and errors are logged. For the same reason Entity Framework does not log the
    /// failures it passes on to the caller: it would write their messages, which can quote row values too.
    /// </summary>
    public static DbContextOptionsBuilder UseRuleStudioDatabase(
        this DbContextOptionsBuilder builder, string connectionString) =>
        builder
            .UseNpgsql(
                new NpgsqlConnectionStringBuilder(connectionString) { IncludeErrorDetail = false }.ConnectionString,
                npgsql => npgsql.MigrationsHistoryTable(HistoryTable, RuleStudioDbContext.Schema))
            .ConfigureWarnings(warnings => warnings.Ignore(
                CoreEventId.SaveChangesFailed, CoreEventId.QueryIterationFailed, RelationalEventId.TransactionError));
}
