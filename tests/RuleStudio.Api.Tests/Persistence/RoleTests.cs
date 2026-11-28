using Npgsql;

namespace RuleStudio.Api.Tests.Persistence;

/// <summary>What <c>deploy/db/roles.sql</c> grants (SPEC 2 section 9, database roles).</summary>
public sealed class RoleTests(StudioDatabaseServer server)
{
    private static readonly string[] Tables =
    [
        "audit_event", "condition", "condition_version", "rule_set", "rule_set_draft", "rule_set_version", "test_case",
    ];

    private static readonly string[] CrudPrivileges = ["SELECT", "INSERT", "UPDATE", "DELETE"];

    private const string Privileges = """
        select r.role, t.tablename, p.privilege
        from pg_tables t
        cross join (values ('rules_studio'), ('rules_engine')) r(role)
        cross join (values ('SELECT'), ('INSERT'), ('UPDATE'), ('DELETE'), ('TRUNCATE'), ('REFERENCES'),
                           ('TRIGGER'), ('MAINTAIN')) p(privilege)
        where t.schemaname = 'rules' and has_table_privilege(r.role, format('rules.%I', t.tablename), p.privilege)
        """;

    private static IEnumerable<string> ExpectedPrivileges() => Tables
        .SelectMany(table => CrudPrivileges
            .Select(privilege => $"rules_studio|{table}|{privilege}"))
        .Append("rules_engine|rule_set|SELECT")
        .Append("rules_engine|rule_set_version|SELECT")
        .Order(StringComparer.Ordinal);

    [Fact]
    public async Task Each_role_has_exactly_its_table_rights()
    {
        await using var database = await server.CreateDatabaseAsync();

        var actual = await database.QueryAsync(Privileges);

        Assert.Equal(ExpectedPrivileges(), actual.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Running_the_script_again_takes_away_rights_it_does_not_give()
    {
        await using var database = await server.CreateDatabaseAsync();
        await database.ExecuteAsAdminAsync("""
            grant select on rules.rule_set_draft to rules_engine;
            grant truncate on rules.audit_event to rules_studio;
            """);

        await server.ApplyRolesAsync(database);

        var actual = await database.QueryAsync(Privileges);
        Assert.Equal(ExpectedPrivileges(), actual.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Only_the_migrator_may_create_in_the_schema()
    {
        await using var database = await server.CreateDatabaseAsync();

        var actual = await database.QueryAsync("""
            select r.role, has_schema_privilege(r.role, 'rules', 'USAGE'), has_schema_privilege(r.role, 'rules', 'CREATE')
            from (values ('rules_engine'), ('rules_migrator'), ('rules_studio')) r(role)
            order by 1
            """);

        Assert.Equal(["rules_engine|True|False", "rules_migrator|True|True", "rules_studio|True|False"], actual);
    }

    [Fact]
    public async Task No_role_is_privileged_on_the_server()
    {
        await using var database = await server.CreateDatabaseAsync();

        var actual = await database.QueryAsync("""
            select rolname from pg_roles
            where rolname in ('rules_engine', 'rules_migrator', 'rules_studio')
              and (rolsuper or rolcreaterole or rolcreatedb or rolbypassrls or rolreplication)
            """);

        Assert.Empty(actual);
    }

    [Theory]
    [InlineData(StudioDatabase.Engine, "select * from rules.rule_set_draft")]
    [InlineData(StudioDatabase.Engine, "select * from rules.audit_event")]
    [InlineData(StudioDatabase.Engine, "select * from rules.test_case")]
    [InlineData(StudioDatabase.Engine, "delete from rules.rule_set_version")]
    [InlineData(StudioDatabase.Studio, "create table rules.other (id int)")]
    [InlineData(StudioDatabase.Studio, "alter table rules.rule_set add column other int")]
    [InlineData(StudioDatabase.Studio, "select * from rules.__ef_migrations_history")]
    public async Task A_role_is_refused_what_it_was_not_given(string role, string sql)
    {
        await using var database = await server.CreateDatabaseAsync();

        var error = await Assert.ThrowsAsync<PostgresException>(() => database.ExecuteAsAsync(role, sql));

        // 42501 for a missing privilege, also for "must be owner".
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, error.SqlState);
    }

    [Fact]
    public async Task The_engine_reads_its_two_tables_and_listens()
    {
        await using var database = await server.CreateDatabaseAsync();

        await database.ExecuteAsAsync(StudioDatabase.Engine, """
            select * from rules.rule_set_version v join rules.rule_set s on s.id = v.rule_set_id;
            listen rules_changed;
            """);
    }

    [Fact]
    public async Task Studio_locks_a_rule_set_row_and_notifies()
    {
        await using var database = await server.CreateDatabaseAsync();

        await database.ExecuteAsAsync(StudioDatabase.Studio, """
            begin;
            select * from rules.rule_set where id = 'loan' for update;
            select pg_notify('rules_changed', 'loan');
            commit;
            """);
    }
}
