using Microsoft.EntityFrameworkCore;

namespace RuleStudio.Api.Tests.Persistence;

/// <summary>
/// The migrated schema is the one of SPEC 2 section 9. The expected side is the SQL of the spec itself, run in a
/// second database, so both sides are read from the PostgreSQL catalogs in the same way.
/// </summary>
public sealed class SchemaTests(StudioDatabaseServer server)
{
    private const string HistoryTable = "__ef_migrations_history";

    private const string Relations = $"""
        select c.relname, c.relkind::text
        from pg_class c join pg_namespace n on n.oid = c.relnamespace
        where n.nspname = 'rules' and c.relname not like '%{HistoryTable}%'
        order by 1
        """;

    // Column order is not compared: the spec's order has no meaning to any reader.
    private const string Columns = $"""
        select c.relname, a.attname, format_type(a.atttypid, a.atttypmod), a.attnotnull, a.attidentity::text,
               a.attgenerated::text, coalesce(pg_get_expr(d.adbin, d.adrelid), ''), coalesce(l.collname, '')
        from pg_attribute a
        join pg_class c on c.oid = a.attrelid
        join pg_namespace n on n.oid = c.relnamespace
        left join pg_attrdef d on d.adrelid = a.attrelid and d.adnum = a.attnum
        left join pg_collation l on l.oid = a.attcollation
        where n.nspname = 'rules' and c.relkind = 'r' and a.attnum > 0 and not a.attisdropped
          and c.relname <> '{HistoryTable}'
        order by 1, 2
        """;

    private const string Constraints = $"""
        select c.relname, k.conname, k.contype::text, pg_get_constraintdef(k.oid)
        from pg_constraint k
        join pg_class c on c.oid = k.conrelid
        join pg_namespace n on n.oid = c.relnamespace
        where n.nspname = 'rules' and c.relname <> '{HistoryTable}'
        order by 1, 2
        """;

    private const string Indexes = $"""
        select tablename, indexname, indexdef from pg_indexes
        where schemaname = 'rules' and tablename <> '{HistoryTable}'
        order by 1, 2
        """;

    [Theory]
    [InlineData(Relations, 15)]
    [InlineData(Columns, 40)]
    [InlineData(Constraints, 20)]
    [InlineData(Indexes, 8)]
    public async Task The_migrated_schema_matches_the_spec(string catalogQuery, int atLeast)
    {
        await using var migrated = await server.CreateDatabaseAsync();
        await using var specified = await server.CreateEmptyDatabaseAsync();
        await specified.ExecuteAsAdminAsync(await SpecSqlAsync());

        var expected = await specified.QueryAsync(catalogQuery);

        // Guards against two empty results being equal.
        Assert.True(expected.Count >= atLeast, $"The spec gives only {expected.Count} rows.");
        Assert.Equal(expected, await migrated.QueryAsync(catalogQuery));
    }

    [Fact]
    public async Task The_migrations_history_is_kept_in_the_rules_schema()
    {
        await using var database = await server.CreateDatabaseAsync();

        var tables = await database.QueryAsync(
            $"select schemaname from pg_tables where tablename = '{HistoryTable}'");

        Assert.Equal(["rules"], tables);
    }

    [Fact]
    public async Task The_migrator_owns_the_schema_and_every_table_in_it()
    {
        await using var database = await server.CreateDatabaseAsync();

        var owners = await database.QueryAsync("""
            select nspowner::regrole::text from pg_namespace where nspname = 'rules'
            union
            select tableowner::text from pg_tables where schemaname = 'rules'
            """);

        Assert.Equal(["rules_migrator"], owners);
    }

    [Fact]
    public async Task Migrating_again_changes_nothing()
    {
        await using var database = await server.CreateDatabaseAsync();
        await using var context = database.CreateContext(StudioDatabase.Migrator);

        await context.Database.MigrateAsync(TestContext.Current.CancellationToken);

        Assert.Empty(await context.Database.GetPendingMigrationsAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task The_model_has_no_change_without_a_migration()
    {
        await using var database = await server.CreateEmptyDatabaseAsync();
        await using var context = database.CreateContext();

        Assert.False(context.Database.HasPendingModelChanges());
    }

    /// <summary>The first SQL block of section 9 of SPEC 2.</summary>
    private static async Task<string> SpecSqlAsync()
    {
        var spec = (await File.ReadAllTextAsync(
                Path.Combine(AppContext.BaseDirectory, "docs", "SPEC-2.md"), TestContext.Current.CancellationToken))
            .ReplaceLineEndings("\n");
        var section = spec.IndexOf("\n## 9. Data model", StringComparison.Ordinal);
        Assert.True(section >= 0, "SPEC 2 has no section 9.");
        const string Fence = "\n```sql\n";
        var start = spec.IndexOf(Fence, section, StringComparison.Ordinal) + Fence.Length;
        var end = spec.IndexOf("\n```", start, StringComparison.Ordinal);
        return spec[start..end];
    }
}
