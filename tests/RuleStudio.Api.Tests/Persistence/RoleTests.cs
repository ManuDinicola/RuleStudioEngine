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

    // What happened cannot be changed afterwards.
    private static readonly string[] AuditPrivileges = ["SELECT", "INSERT"];

    private const string Privileges = """
        select r.role, t.tablename, p.privilege
        from pg_tables t
        cross join (values ('rules_studio'), ('rules_engine')) r(role)
        cross join (values ('SELECT'), ('INSERT'), ('UPDATE'), ('DELETE'), ('TRUNCATE'), ('REFERENCES'),
                           ('TRIGGER'), ('MAINTAIN')) p(privilege)
        where t.schemaname = 'rules' and has_table_privilege(r.role, format('rules.%I', t.tablename), p.privilege)
        """;

    // Role | the database: connect, temporary, create | schema public: usage, create | schema rules: usage, create
    private const string DatabaseAndSchemaRights = """
        select r.role,
               has_database_privilege(r.role, current_database(), 'CONNECT'),
               has_database_privilege(r.role, current_database(), 'TEMPORARY'),
               has_database_privilege(r.role, current_database(), 'CREATE'),
               has_schema_privilege(r.role, 'public', 'USAGE'),
               has_schema_privilege(r.role, 'public', 'CREATE'),
               has_schema_privilege(r.role, 'rules', 'USAGE'),
               has_schema_privilege(r.role, 'rules', 'CREATE')
        from (values ('public'), ('rules_engine'), ('rules_migrator'), ('rules_studio')) r(role)
        order by 1
        """;

    private static readonly string[] ExpectedDatabaseAndSchemaRights =
    [
        "public|False|False|False|False|False|False|False",
        "rules_engine|True|False|False|False|False|True|False",
        "rules_migrator|True|False|False|False|False|True|True",
        "rules_studio|True|False|False|False|False|True|False",
    ];

    [Fact]
    public async Task Public_has_nothing_and_the_roles_only_connect()
    {
        await using var database = await server.CreateDatabaseAsync();

        var actual = await database.QueryAsync(DatabaseAndSchemaRights);

        Assert.Equal(ExpectedDatabaseAndSchemaRights, actual);
    }

    [Fact]
    public async Task Running_the_script_again_takes_away_database_schema_and_public_grants()
    {
        await using var database = await server.CreateDatabaseAsync();
        await database.ExecuteAsAdminAsync("""
            do $$ begin
              execute format('grant connect, temporary, create on database %I to public, rules_studio, rules_engine',
                             current_database());
              execute format('grant temporary, create on database %I to rules_migrator', current_database());
            end $$;
            grant usage, create on schema public to public, rules_studio, rules_engine, rules_migrator;
            grant usage, create on schema rules to public, rules_studio, rules_engine;
            grant select on all tables in schema rules to public;
            """);

        await server.ApplyRolesAsync(database);

        Assert.Equal(ExpectedDatabaseAndSchemaRights, await database.QueryAsync(DatabaseAndSchemaRights));
        Assert.Equal(ExpectedPrivileges(), (await database.QueryAsync(Privileges)).Order(StringComparer.Ordinal));
        Assert.Empty(await database.QueryAsync("""
            select relname from pg_class
            where relnamespace = 'rules'::regnamespace and relkind = 'r' and has_table_privilege('public', oid, 'SELECT')
            """));
    }

    [Theory]
    [InlineData("alter role rules_engine superuser")]
    [InlineData("alter role rules_studio createdb")]
    [InlineData("alter role rules_studio createrole")]
    [InlineData("alter role rules_migrator replication")]
    [InlineData("alter role rules_engine bypassrls")]
    [InlineData("grant pg_read_all_data to rules_engine")]
    [InlineData("grant rules_migrator to rules_studio")]
    public async Task The_script_refuses_a_role_that_can_do_more(string widening)
    {
        await using var database = await server.CreateDatabaseAsync();

        var error = await Assert.ThrowsAsync<PostgresException>(
            () => server.RunRolesScriptAfterAsync(database, widening));

        Assert.Equal(PostgresErrorCodes.RaiseException, error.SqlState);
        Assert.Contains("rules_", error.MessageText, StringComparison.Ordinal);
    }

    private static IEnumerable<string> ExpectedPrivileges() => Tables
        .SelectMany(table => (table == "audit_event" ? AuditPrivileges : CrudPrivileges)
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
            grant truncate, update, delete on rules.audit_event to rules_studio;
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
    [InlineData(StudioDatabase.Studio, "update rules.audit_event set actor = 'nobody'")]
    [InlineData(StudioDatabase.Studio, "delete from rules.audit_event")]
    [InlineData(StudioDatabase.Studio, "create table rules.other (id int)")]
    [InlineData(StudioDatabase.Studio, "alter table rules.rule_set add column other int")]
    [InlineData(StudioDatabase.Studio, "select * from rules.__ef_migrations_history")]
    [InlineData(StudioDatabase.Studio, "create temporary table other (id int)")]
    [InlineData(StudioDatabase.Engine, "create temporary table other (id int)")]
    [InlineData(StudioDatabase.Migrator, "create table public.other (id int)")]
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
